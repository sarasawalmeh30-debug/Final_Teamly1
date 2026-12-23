using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    RoleManager<IdentityRole> roles,
    TEAMLY.Web.Services.TeamlyEmailSender emailSender,
    TEAMLY.Web.Services.FirstLoginCodes codes,
    TeamlyDbContext db) : ControllerBase
{
    private static readonly HashSet<string> SelfServiceRoles = new(StringComparer.Ordinal)
        { "Client", "IndividualProvider", "CompanyProvider" };

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterAccountRequest input)
    {
        var role = string.IsNullOrWhiteSpace(input.Role) ? "Client" : input.Role.Trim();
        if (!SelfServiceRoles.Contains(role)) return BadRequest(new { error = "Unsupported account role." });
        if (role == "Client" && (input.Password.Length < 10 ||
            !input.Password.Any(c => !char.IsAsciiLetterOrDigit(c) && !char.IsWhiteSpace(c)) ||
            !input.Password.Any(char.IsAsciiLetterUpper) || !input.Password.Any(char.IsAsciiLetterLower) ||
            !input.Password.Any(char.IsAsciiDigit)))
            return BadRequest(new { field = "password", error = "Use at least 10 characters, including an uppercase letter, a lowercase letter, a number and a symbol." });
        var email = input.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
            return Conflict(new { field = "email", error = "An account with this email already exists." });
        if (role is "IndividualProvider" or "CompanyProvider" && !string.IsNullOrWhiteSpace(input.PhoneNumber))
        {
            static string Digits(string? value) => new(value?.Where(char.IsDigit).ToArray() ?? []);
            var phone = Digits(input.PhoneNumber);
            var existingPhones = await db.Users.AsNoTracking().Where(x => x.PhoneNumber != null).Select(x => x.PhoneNumber).ToListAsync();
            if (existingPhones.Any(value => Digits(value) == phone))
                return Conflict(new { field = "phoneNumber", error = "This phone number is already linked to a provider account." });
        }

        List<ServiceCategory> selectedCategories = [];
        if (role is "IndividualProvider" or "CompanyProvider")
        {
            if (string.IsNullOrWhiteSpace(input.PricingUnit) || input.PricingQuantity == null)
                return BadRequest(new { message = "Choose a pricing unit and the quantity covered by this price." });
            var requestedServices = (input.ServiceCategory ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            selectedCategories = await db.ServiceCategories.Where(x => x.IsActive && requestedServices.Contains(x.Name)).ToListAsync();
            if (input.Terms == null || input.Terms.Length != requestedServices.Length ||
                input.Terms.Any(t => t == null || !t.Valid()) ||
                requestedServices.Any(name => input.Terms.Count(t => t.Service == name) != 1))
                return BadRequest(new { error = "Complete the price, deposit and policies for every selected service." });
            if (requestedServices.Length == 0 || selectedCategories.Count != requestedServices.Length)
                return BadRequest(new { field = "serviceCategory", error = "Choose one or more currently available services." });
        }

        var roleEntry = await roles.FindByNameAsync(role);
        if (roleEntry is null)
        {
            var roleResult = await roles.CreateAsync(new IdentityRole(role));
            if (!roleResult.Succeeded) return IdentityErrors(roleResult);
        }

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = input.DisplayName.Trim(),
            PhoneNumber = input.PhoneNumber?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        await using var transaction = await db.Database.BeginTransactionAsync();
        var created = await users.CreateAsync(user, input.Password);
        if (!created.Succeeded) return IdentityErrors(created);

        var assigned = await users.AddToRoleAsync(user, role);
        if (!assigned.Succeeded)
        {
            await users.DeleteAsync(user);
            return IdentityErrors(assigned);
        }

        if (role == "Client")
        {
            db.ClientProfiles.Add(new ClientProfile { UserId = user.Id, Location = input.Location?.Trim() });
        }
        else
        {
            var category = selectedCategories.FirstOrDefault();
            db.ProviderProfiles.Add(new ProviderProfile
            {
                UserId = user.Id,
                ApprovalStatus = "Pending Approval", IsActive = false,
                Offers = input.Terms!.Select(t => new ServiceOffer {
                    ServiceCategoryId = selectedCategories.Single(c => c.Name == t.Service).Id,
                    Content = System.Text.Json.JsonSerializer.Serialize(t)
                }).ToList(),
                DisplayBusinessName = user.DisplayName,
                ProviderType = role == "CompanyProvider" ? "Company" : "Individual",
                Location = input.Location?.Trim() ?? "",
                ServiceCategory = input.ServiceCategory?.Trim() ?? "",
                ServiceCategoryId = category?.Id,
                Description = input.Description?.Trim() ?? "",
                StartingPrice = input.StartingPrice,
                PricingUnit = input.PricingUnit!,
                PricingQuantity = input.PricingQuantity!.Value
            });
        }
        var adminUserIds = await (from userRole in db.UserRoles
            join adminRole in db.Roles on userRole.RoleId equals adminRole.Id
            where adminRole.Name == "Admin"
            select userRole.UserId).ToListAsync();
        var accountType = role == "Client" ? "Client" : role == "CompanyProvider" ? "Company provider" : "Individual provider";
        db.Notifications.AddRange(adminUserIds.Select(adminId => new Notification
        {
            UserId = adminId,
            Kind = "registration",
            Title = $"{accountType} registered",
            Body = $"{user.DisplayName} ({user.Email}) created a {accountType.ToLowerInvariant()} account."
        }));
        if (role != "Client") AssistantWelcome.Register(db, user.Id);
        else db.UserTokens.Add(new IdentityUserToken<string> { UserId = user.Id, LoginProvider = "TEAMLY", Name = "FirstLoginCodeRequired", Value = "1" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (role == "Client") return await BeginVerification(user, false);

        // The pending provider session allows portfolio uploads and terms review only.
        await signIn.SignInAsync(user, false);
        return await SignedIn(user);
    }

    private async Task<IActionResult> BeginVerification(AppUser user, bool remember)
    {
        HttpContext.Session.SetString("verify-user", user.Id);
        HttpContext.Session.SetString("verify-stamp", user.SecurityStamp!);
        HttpContext.Session.SetString("verify-remember", remember ? "1" : "0");
        // The browser opens the dialog before requesting delivery through the pending session.
        if (Request.Headers["X-Teamly-Verification"] == "dialog")
            return Accepted(new { verificationRequired = true, delivery = "pending" });
        return await DeliverCode(user);
    }

    private async Task<IActionResult> DeliverCode(AppUser user)
    {
        var (code, delivery) = codes.Issue(user.Id);
        if (code is not null)
        {
            var sent = await emailSender.SendRegistrationAsync(user.Email!, user.DisplayName, code);
            codes.RecordDelivery(user.Id, code, sent);
            delivery = sent ? "sent" : "failed";
        }
        return Accepted(new { verificationRequired = true, delivery });
    }

    private async Task<bool> IsProvider(AppUser user) =>
        await users.IsInRoleAsync(user, "IndividualProvider") || await users.IsInRoleAsync(user, "CompanyProvider");

    private async Task<AppUser?> PendingUser()
    {
        var id = HttpContext.Session.GetString("verify-user");
        if (id is null) return null;
        var user = await users.FindByIdAsync(id);
        return user is not null && !user.EmailConfirmed && !await IsProvider(user) &&
            user.SecurityStamp == HttpContext.Session.GetString("verify-stamp") &&
            !await users.IsLockedOutAsync(user) ? user : null;
    }

    private static string ResetKey(AppUser user) => $"reset:{user.Id}:{user.SecurityStamp}";

    [AllowAnonymous, HttpPost("password-reset/request")]
    public async Task<IActionResult> RequestReset(ResetEmail input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is not null)
        {
            var key = ResetKey(user);
            var (code, _) = codes.Issue(key);
            if (code is not null)
                codes.RecordDelivery(key, code, await emailSender.SendResetCodeAsync(user.Email!, user.DisplayName, code));
        }
        return Accepted(new { message = "If this email is registered, check your inbox for the code." });
    }

    [AllowAnonymous, HttpPost("password-reset/verify")]
    public async Task<IActionResult> VerifyReset(ResetEmailCode input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null || !codes.Consume(ResetKey(user), input.Code))
            return BadRequest(new { error = "Incorrect or expired code. After five attempts, request a new code." });
        return Ok(new { token = await users.GeneratePasswordResetTokenAsync(user) });
    }

    [AllowAnonymous, HttpPost("password-reset/complete")]
    public async Task<IActionResult> CompleteReset(ResetPassword input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null) return BadRequest(new { error = "Request a new reset code." });
        var result = await users.ResetPasswordAsync(user, input.Token, input.NewPassword);
        if (!result.Succeeded) return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });
        return Ok(new { message = "Password updated." });
    }

    [AllowAnonymous, HttpPost("resend-code")]
    public async Task<IActionResult> ResendCode()
    {
        var user = await PendingUser();
        return user is null ? Unauthorized(new { error = "Please sign in again." }) : await DeliverCode(user);
    }

    [AllowAnonymous, HttpPost("verify-code")]
    public async Task<IActionResult> VerifyCode(VerifyEmailCode input)
    {
        var user = await PendingUser();
        if (user is null) return Unauthorized(new { error = "Please sign in again." });
        if (!codes.Consume(user.Id, input.Code))
            return BadRequest(new { error = "Incorrect or expired code. After five attempts, request a new code." });
        var result = await users.ConfirmEmailAsync(user, await users.GenerateEmailConfirmationTokenAsync(user));
        if (!result.Succeeded) return IdentityErrors(result);
        var remember = HttpContext.Session.GetString("verify-remember") == "1";
        foreach (var key in new[] { "verify-user", "verify-remember", "verify-stamp" }) HttpContext.Session.Remove(key);
        await signIn.SignInAsync(user, remember);
        return await SignedIn(user);
    }

    [AllowAnonymous]
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(string userId, string token)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null || !(await users.ConfirmEmailAsync(user, token)).Succeeded)
            return new ContentResult { StatusCode = 400, ContentType = "text/plain; charset=utf-8", Content = "رابط التأكيد غير صالح أو انتهت صلاحيته." };
        return Content("تم تأكيد بريدك الإلكتروني بنجاح. يمكنك الرجوع إلى TEAMLY.", "text/plain; charset=utf-8");
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginAccountRequest input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null) return Unauthorized(new { error = "Email or password is incorrect." });
        if (!user.EmailConfirmed && !await IsProvider(user) && await users.GetAuthenticationTokenAsync(user, "TEAMLY", "FirstLoginCodeRequired") == "1")
        {
            var passwordCheck = await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true);
            if (!passwordCheck.Succeeded) return Unauthorized(new { error = "Email or password is incorrect." });
            return await BeginVerification(user, input.RememberMe);
        }
        var result = await signIn.PasswordSignInAsync(user, input.Password, input.RememberMe, lockoutOnFailure: true);
        if (!result.Succeeded) return Unauthorized(new { error = "Email or password is incorrect." });
        return await SignedIn(user);
    }

    private async Task<IActionResult> SignedIn(AppUser user)
    {
        var profile = await db.ProviderProfiles.Where(p => p.UserId == user.Id)
            .Select(p => new { p.ApprovalStatus, p.IsActive, HasPlan = p.Subscriptions.Any(s => s.Status == "Active" &&
                (s.Price == 0 || s.RenewsAt == null || s.RenewsAt > DateTime.UtcNow)) }).SingleOrDefaultAsync();
        if (profile is { ApprovalStatus: "Approved", IsActive: true })
            await AssistantWelcome.StartLogin(db, HttpContext.Session, user.Id);
        return Ok(new { user.Id, user.Email, user.DisplayName, roles = await users.GetRolesAsync(user),
            nextPage = profile == null ? null : profile.ApprovalStatus != "Approved" ? "/Provider/Terms/Index"
                : !profile.HasPlan ? "/Provider/Subscription/Index?onboarding=1" : null });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await HttpContext.Session.CommitAsync();
        await signIn.SignOutAsync();
        return Ok(new { message = "Signed out." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(new { user.Id, user.Email, user.DisplayName, roles = await users.GetRolesAsync(user) });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordAccountRequest input)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var result = await users.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded) return IdentityErrors(result);
        await signIn.RefreshSignInAsync(user);
        return Ok(new { message = "Password changed." });
    }

    private ObjectResult IdentityErrors(IdentityResult result)
    {
        var errors = result.Errors.GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        return new ObjectResult(new ValidationProblemDetails(errors) { Status = StatusCodes.Status400BadRequest })
            { StatusCode = StatusCodes.Status400BadRequest };
    }
}

public sealed record RegisterAccountRequest(
    [Required, MaxLength(120)] string DisplayName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8)] string Password,
    string? Role,
    [MaxLength(160)] string? Location,
    [MaxLength(600)] string? ServiceCategory,
    [Range(0, 100000000)] decimal? StartingPrice,
    [MaxLength(30)] string? PhoneNumber,
    [MaxLength(2000)] string? Description, Terms[]? Terms = null,
    [RegularExpression("^(hour|photo|video|favor|item|package)$")] string? PricingUnit = null,
    [Range(1, int.MaxValue)] int? PricingQuantity = null);

public sealed record LoginAccountRequest([Required, EmailAddress] string Email, [Required] string Password, bool RememberMe = false);
public sealed record ChangePasswordAccountRequest([Required] string CurrentPassword, [Required, MinLength(8)] string NewPassword);

public sealed record VerifyEmailCode([Required, RegularExpression(@"^[0-9]{6}$")] string Code);

public sealed record ResetEmail([Required, EmailAddress, MaxLength(256)] string Email);
public sealed record ResetEmailCode([Required, EmailAddress] string Email, [Required, RegularExpression("^[0-9]{6}$")] string Code);
public sealed record ResetPassword([Required, EmailAddress] string Email, [Required] string Token, [Required, MinLength(10)] string NewPassword);