using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Sign-in, client registration, email confirmation and password reset.</summary>
[AllowAnonymous]
public sealed class AccountController(Accounts accounts, TeamlyDbContext db) : ClientController
{
    [HttpGet]
    public IActionResult Login(string? returnTo)
    {
        accounts.ForgetReset();
        return View(new LoginPageViewModel { ReturnTo = returnTo });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginForm form, string? returnTo)
    {
        if (ModelState.IsValid)
        {
            if (await accounts.SignIn(form.Email, form.Password, form.RememberMe, returnTo) is { } next)
                return Done(() => LocalRedirect(next), new { next });
            ModelState.AddModelError("", "Email or password is incorrect.");
        }
        return Refused(() => View(new LoginPageViewModel { Form = form, ReturnTo = returnTo }));
    }

    [HttpGet]
    public IActionResult ChooseAccount(string? returnTo) => View(model: returnTo);

    [HttpGet]
    public IActionResult Register(string? returnTo) => View(new RegisterPageViewModel { ReturnTo = returnTo });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(ClientRegistrationForm form, string? returnTo)
    {
        if (!string.Equals(form.Email?.Trim(), form.ConfirmEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(form.ConfirmEmail), "Re-enter the same email address.");
        if (ModelState.IsValid)
        {
            if (await accounts.RegisterClient(form.FullName, form.Email!, form.Password, form.Location, returnTo) is not { } problem)
                return Done(() => RedirectToAction(nameof(Confirm)), new { next = Accounts.ConfirmPage });
            ModelState.AddModelError(problem.Field, problem.Message);
        }
        return Refused(() => View(new RegisterPageViewModel { Form = form, ReturnTo = returnTo }));
    }

    // ---- Email confirmation

    /// <summary>Shows the page the client came from with the code popup open. The popup asks for the first code itself.</summary>
    [HttpGet]
    public Task<IActionResult> Confirm() => ConfirmView("pending", null);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendCode()
    {
        if (await accounts.WaitingForCode() is not { } waiting) return SignInAgain();
        var delivery = await accounts.SendCode(waiting.User);
        return WantsData ? Ok(new { delivery }) : await ConfirmView(delivery, null);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? code)
    {
        if (await accounts.WaitingForCode() is not { } waiting) return SignInAgain();
        var (next, error) = await accounts.ConfirmCode(waiting.User, code);
        if (next is not null) return Done(() => LocalRedirect(next), new { next });
        return WantsData ? Conflict(new { error }) : await ConfirmView("recent", error);
    }

    private async Task<IActionResult> ConfirmView(string delivery, string? error)
    {
        if (await accounts.WaitingForCode() is not { } waiting) return RedirectToAction(nameof(Login));
        var prompt = new CodePrompt(waiting.User.Email!, delivery, error);
        return waiting.Page == nameof(Register) ? View(nameof(Register), new RegisterPageViewModel { Code = prompt })
            : View(nameof(Login), new LoginPageViewModel { Code = prompt });
    }

    private IActionResult SignInAgain()
    {
        if (WantsData) return Unauthorized(new { error = "Please sign in again." });
        ModelState.AddModelError("", "Please sign in again.");
        return View(nameof(Login), new LoginPageViewModel());
    }

    // ---- Password reset

    private const string ResetSent = "If the email is registered, check your inbox or spam folder. You can request another code after one minute.";

    private ViewResult ResetView(string? message = null, string? error = null)
    {
        var (email, step) = accounts.ResetProgress;
        return View(nameof(Login), new LoginPageViewModel { Reset = new(step, email, message, error) });
    }

    /// <summary>Emails a reset code. Without an address it sends another code to the one already given.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword([EmailAddress, StringLength(256)] string? email)
    {
        email ??= accounts.ResetProgress.Email;
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(email))
        {
            accounts.ForgetReset();
            return ResetView(error: "Enter a valid email address.");
        }
        await accounts.SendResetCode(email);
        return RedirectToAction(nameof(Reset));
    }

    [HttpGet]
    public IActionResult Reset() => accounts.ResetProgress.Step switch
    {
        1 => RedirectToAction(nameof(Login)),
        2 => ResetView(ResetSent),
        _ => ResetView()
    };

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckResetCode(string? code) =>
        await accounts.CheckResetCode(code) is { } error ? ResetView(error: error) : RedirectToAction(nameof(Reset));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string? password, string? confirmPassword)
    {
        if (!Regex.IsMatch(password ?? "", ClientRegistrationForm.StrongPassword)) return ResetView(error: Accounts.PasswordRule);
        if (password != confirmPassword) return ResetView(error: "Passwords do not match.");
        if (await accounts.ResetPassword(password!) is { } error) return ResetView(error: error);
        return View(nameof(Login), new LoginPageViewModel { Reset = new(4) });
    }

    // ---- What the menus and scripts of every page need

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await accounts.SignOut();
        return Done(() => RedirectToAction(nameof(Login)));
    }

    /// <summary>The signed-in account for the menus, or nothing for a visitor.</summary>
    [HttpGet]
    public async Task<IActionResult> Current()
    {
        if (await db.Users.AsNoTracking().Where(x => x.Id == UserId).Select(x => new { x.Id, x.Email, x.DisplayName, x.LastPage }).SingleOrDefaultAsync() is not { } user)
            return NoContent();
        var roles = LastPage.RolesOf(User);
        return Ok(new { user.Id, user.Email, user.DisplayName, roles, workspace = Accounts.MayOpen(roles, user.LastPage) ? user.LastPage : Accounts.Landing(roles) });
    }

    /// <summary>The anti-forgery token for forms that a script sends.</summary>
    [HttpGet]
    public IActionResult Token([FromServices] IAntiforgery antiforgery) =>
        Ok(new { requestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
}
