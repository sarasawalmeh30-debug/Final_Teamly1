using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Sign-in, registration, email codes and password reset. Every account is stored by ASP.NET Core Identity.</summary>
public sealed partial class Accounts(TeamlyDbContext db, UserManager<AppUser> users, SignInManager<AppUser> signIn, RoleManager<IdentityRole> roles,
    TeamlyEmailSender email, FirstLoginCodes codes, PortfolioFiles portfolio, IHttpContextAccessor http)
{
    public const string PasswordRule = "Use at least 10 characters, including an uppercase letter, a lowercase letter, a number and a symbol.";
    private const string WrongCode = "Incorrect or expired code. After five attempts, request a new code.";
    private const string ExpiredReset = "Request a new reset code.";

    private ISession Session => http.HttpContext!.Session;

    /// <summary>What went wrong, by form field. An empty field name means the whole form.</summary>
    public sealed record Problem(string Field, string Message);

    // ---- Sign-in

    /// <summary>Returns the page to open next, or null when the email or password is wrong.</summary>
    public async Task<string?> SignIn(string address, string password, bool remember, string? returnTo)
    {
        var user = await users.FindByEmailAsync(address.Trim());
        if (user is null) return null;
        if (!user.EmailConfirmed && !await IsProvider(user) && await users.GetAuthenticationTokenAsync(user, "TEAMLY", "FirstLoginCodeRequired") == "1")
        {
            if (!(await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded) return null;
            StartConfirmation(user, remember, returnTo, "Login");
            return ConfirmPage;
        }
        if (!(await signIn.PasswordSignInAsync(user, password, remember, lockoutOnFailure: true)).Succeeded) return null;
        return await Enter(user, returnTo);
    }

    public async Task SignOut()
    {
        Session.Clear();
        await Session.CommitAsync();
        await signIn.SignOutAsync();
    }

    private async Task<bool> IsProvider(AppUser user) =>
        await users.IsInRoleAsync(user, "IndividualProvider") || await users.IsInRoleAsync(user, "CompanyProvider");

    /// <summary>Prepares the first-visit welcome and picks the page to open after sign-in.</summary>
    private async Task<string> Enter(AppUser user, string? returnTo)
    {
        var profile = await db.ProviderProfiles.Where(p => p.UserId == user.Id)
            .Select(p => new { p.ApprovalStatus, p.IsActive, HasPlan = p.Subscriptions.Any(s => s.Status == "Active") }).SingleOrDefaultAsync();
        if (profile is { ApprovalStatus: "Approved", IsActive: true }) await AssistantWelcome.StartLogin(db, Session, user.Id);
        if (profile is not null && profile.ApprovalStatus != "Approved") return "/Provider/Terms/Index";
        if (profile is { HasPlan: false }) return "/Provider/Subscription/Index?onboarding=1";
        var mine = await users.GetRolesAsync(user);
        return MayOpen(mine, returnTo) ? returnTo! : Landing(mine);
    }

    public static string Landing(ICollection<string> roles) => roles.Contains("Admin") ? "/Admin/Dashboard/Index"
        : roles.Contains("IndividualProvider") || roles.Contains("CompanyProvider") ? "/Provider/Dashboard/Index"
        : roles.Contains("Client") ? "/Client/AiChat/Index" : "/";

    /// <summary>Only a local page that belongs to the account's own workspace.</summary>
    public static bool MayOpen(ICollection<string> roles, string? page)
    {
        if (string.IsNullOrEmpty(page) || page.Contains('\\') || page.Any(char.IsControl)) return false;
        return (roles.Contains("Admin") ? AdminPages() : roles.Contains("Client") ? ClientPages()
            : roles.Contains("IndividualProvider") || roles.Contains("CompanyProvider") ? ProviderPages() : null)?.IsMatch(page) == true;
    }

    [GeneratedRegex(@"^/(admin|bookings)/|^/client/settings/", RegexOptions.IgnoreCase)] private static partial Regex AdminPages();
    [GeneratedRegex(@"^/(client/(?!account/)|bookings/)", RegexOptions.IgnoreCase)] private static partial Regex ClientPages();
    [GeneratedRegex(@"^/(provider|company|bookings)/|^/client/(conversation|settings|meeting)/", RegexOptions.IgnoreCase)] private static partial Regex ProviderPages();

    // ---- Email confirmation of a new client. The browser session remembers who is waiting; the code itself stays on the server.

    public const string ConfirmPage = "/Client/Account/Confirm";

    /// <summary>The client who still has to confirm an email address, and the page the popup opens on.</summary>
    public sealed record Confirmation(AppUser User, string Page);

    private void StartConfirmation(AppUser user, bool remember, string? returnTo, string page)
    {
        Session.SetString("verify-user", user.Id);
        Session.SetString("verify-stamp", user.SecurityStamp!);
        Session.SetString("verify-remember", remember ? "1" : "0");
        Session.SetString("verify-page", page);
        Session.SetString("verify-return", returnTo ?? "");
    }

    public async Task<Confirmation?> WaitingForCode()
    {
        if (Session.GetString("verify-user") is not { } id || await users.FindByIdAsync(id) is not { } user) return null;
        return !user.EmailConfirmed && !await IsProvider(user) && user.SecurityStamp == Session.GetString("verify-stamp")
            && !await users.IsLockedOutAsync(user) ? new(user, Session.GetString("verify-page") ?? "Login") : null;
    }

    /// <summary>Emails a code and returns sent, failed or recent.</summary>
    public async Task<string> SendCode(AppUser user)
    {
        var (code, delivery) = codes.Issue(user.Id);
        if (code is null) return delivery;
        var sent = await email.SendRegistrationAsync(user.Email!, user.DisplayName, code);
        codes.RecordDelivery(user.Id, code, sent);
        return sent ? "sent" : "failed";
    }

    public async Task<(string? Next, string? Error)> ConfirmCode(AppUser user, string? code)
    {
        if (!codes.Consume(user.Id, Digits(code))) return (null, WrongCode);
        var result = await users.ConfirmEmailAsync(user, await users.GenerateEmailConfirmationTokenAsync(user));
        if (!result.Succeeded) return (null, Describe(result));
        var (remember, returnTo) = (Session.GetString("verify-remember") == "1", Session.GetString("verify-return"));
        foreach (var key in new[] { "verify-user", "verify-stamp", "verify-remember", "verify-page", "verify-return" }) Session.Remove(key);
        await signIn.SignInAsync(user, remember);
        return (await Enter(user, returnTo), null);
    }

    // ---- Password reset. The address and the reset token stay in the server session between the steps.

    public (string? Email, int Step) ResetProgress => Session.GetString("reset-email") is not { } address ? (null, 1)
        : (address, Session.GetString("reset-token") is null ? 2 : 3);

    /// <summary>The answer never says whether the address has an account.</summary>
    public async Task SendResetCode(string address)
    {
        Session.SetString("reset-email", address.Trim());
        Session.Remove("reset-token");
        if (await users.FindByEmailAsync(address.Trim()) is not { } user) return;
        var key = ResetKey(user);
        if (codes.Issue(key).Code is { } code)
            codes.RecordDelivery(key, code, await email.SendResetCodeAsync(user.Email!, user.DisplayName, code));
    }

    public async Task<string?> CheckResetCode(string? code)
    {
        if (ResetProgress.Email is not { } address) return ExpiredReset;
        if (await users.FindByEmailAsync(address) is not { } user || !codes.Consume(ResetKey(user), Digits(code))) return WrongCode;
        Session.SetString("reset-token", await users.GeneratePasswordResetTokenAsync(user));
        return null;
    }

    public async Task<string?> ResetPassword(string password)
    {
        if (ResetProgress is not { Step: 3, Email: { } address } || await users.FindByEmailAsync(address) is not { } user) return ExpiredReset;
        var result = await users.ResetPasswordAsync(user, Session.GetString("reset-token")!, password);
        if (!result.Succeeded) return Describe(result);
        ForgetReset();
        return null;
    }

    public void ForgetReset()
    {
        Session.Remove("reset-email");
        Session.Remove("reset-token");
    }

    private static string ResetKey(AppUser user) => $"reset:{user.Id}:{user.SecurityStamp}";

    /// <summary>Codes may be typed with Arabic numerals.</summary>
    private static string Digits(string? code) => string.Concat((code ?? "").Trim().Select(c => c is >= '٠' and <= '٩' ? (char)(c - '٠' + '0') : c));

    private static string Describe(IdentityResult result) => string.Join(" ", result.Errors.Select(e => e.Description));

    // ---- Registration

    /// <summary>Creates a client account that waits for its email code.</summary>
    public async Task<Problem?> RegisterClient(string name, string address, string password, string location, string? returnTo)
    {
        if (await Taken(address)) return new("Email", "An account with this email already exists.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (user, problem) = await Create(name, address, password, null, "Client");
        if (user is null) return problem;
        db.ClientProfiles.Add(new ClientProfile { UserId = user.Id, Location = location.Trim() });
        db.UserTokens.Add(new IdentityUserToken<string> { UserId = user.Id, LoginProvider = "TEAMLY", Name = "FirstLoginCodeRequired", Value = "1" });
        await TellAdmins(user, "Client");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        StartConfirmation(user, false, returnTo, "Register");
        return null;
    }

    public sealed record NewProvider(bool Company, string Name, string? Representative, string Email, string Password, string Phone, string Location,
        string[] Services, string? Description, Terms[] Terms, IReadOnlyCollection<IFormFile> Files);

    /// <summary>Creates a provider account with its terms and portfolio, and signs it in to wait for approval.</summary>
    public async Task<(Problem? Problem, bool FilesSaved)> RegisterProvider(NewProvider input, CancellationToken ct)
    {
        if (await Taken(input.Email)) return (new("Email", "An account with this email already exists."), false);
        var phone = Numbers(input.Phone);
        var phones = await db.Users.AsNoTracking().Where(x => x.PhoneNumber != null).Select(x => x.PhoneNumber).ToListAsync(ct);
        if (phones.Any(value => Numbers(value) == phone)) return (new("Phone", "This phone number is already linked to a provider account."), false);
        var services = input.Services.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var categories = await db.ServiceCategories.Where(x => x.IsActive && services.Contains(x.Name)).ToListAsync(ct);
        if (services.Length == 0 || categories.Count != services.Length) return (new("Services", "Choose one or more currently available services."), false);
        if (input.Terms.Length != services.Length || input.Terms.Any(t => t is null || !t.Valid()) || services.Any(name => input.Terms.Count(t => t.Service == name) != 1))
            return (new("", "Complete the price, deposit and policies for every selected service."), false);

        var transaction = await db.Database.BeginTransactionAsync(ct);
        ProviderProfile profile;
        AppUser? user;
        await using (transaction)
        {
            (user, var problem) = await Create(input.Name, input.Email, input.Password, input.Phone, input.Company ? "CompanyProvider" : "IndividualProvider");
            if (user is null) return (problem, false);
            profile = new ProviderProfile
            {
                UserId = user.Id, ApprovalStatus = "Pending Approval", IsActive = false,
                Offers = input.Terms.Select(t => new ServiceOffer
                {
                    ServiceCategoryId = categories.Single(c => c.Name == t.Service).Id, Content = System.Text.Json.JsonSerializer.Serialize(t)
                }).ToList(),
                DisplayBusinessName = user.DisplayName, Representative = input.Company ? input.Representative?.Trim() : null,
                ProviderType = input.Company ? "Company" : "Individual", Location = input.Location.Trim(),
                ServiceCategory = string.Join(", ", services), ServiceCategoryId = categories[0].Id, Description = input.Description?.Trim() ?? ""
            };
            profile.ListPrice(input.Terms);
            db.ProviderProfiles.Add(profile);
            await TellAdmins(user, input.Company ? "Company provider" : "Individual provider");
            AssistantWelcome.Register(db, user.Id);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        // The pending account can only finish its application until an administrator approves it.
        await signIn.SignInAsync(user, false);
        try { await portfolio.Save(profile.Id, input.Files, ct); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return (null, false); }
        return (null, true);
    }

    private async Task<bool> Taken(string address) => await users.FindByEmailAsync(address.Trim()) is not null;

    /// <summary>The last nine digits, so 0791234567 and +962 79 123 4567 are the same phone.</summary>
    private static string Numbers(string? value) => string.Concat((value ?? "").Where(char.IsDigit).TakeLast(9));

    private async Task<(AppUser? User, Problem? Problem)> Create(string name, string address, string password, string? phone, string role)
    {
        if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
        var user = new AppUser { UserName = address.Trim(), Email = address.Trim(), DisplayName = name.Trim(), PhoneNumber = phone?.Trim(), CreatedAt = DateTime.UtcNow };
        var created = await users.CreateAsync(user, password);
        if (created.Succeeded) created = await users.AddToRoleAsync(user, role);
        if (created.Succeeded) return (user, null);
        return (null, new(created.Errors.Any(e => e.Code.StartsWith("Password")) ? "Password" : created.Errors.Any(e => e.Code.Contains("Email") || e.Code.Contains("UserName")) ? "Email" : "",
            Describe(created)));
    }

    private async Task TellAdmins(AppUser user, string type)
    {
        var admins = await (from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id where role.Name == "Admin" select link.UserId).ToListAsync();
        db.Notifications.AddRange(admins.Select(id => new Notification
        {
            UserId = id, Kind = "registration", Title = $"{type} registered",
            Body = $"{user.DisplayName} ({user.Email}) created a {type.ToLowerInvariant()} account."
        }));
    }
}
