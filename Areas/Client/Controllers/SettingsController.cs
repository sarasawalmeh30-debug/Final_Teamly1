using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Account settings for every role. Terms and privacy are also open to guests.</summary>
public sealed class SettingsController(UserManager<AppUser> users, SignInManager<AppUser> signIn) : ClientController
{
    private static readonly string[] Views = ["password", "email", "terms", "privacy"];

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Index(string? view, string? role, string? from)
    {
        var user = await users.GetUserAsync(User);
        var policy = view is "terms" or "privacy";
        if (user is null && !policy) return Challenge();
        // A policy opened from a public page has no account menu around it.
        return View(Page(user, view, policy && (string.IsNullOrEmpty(role) || from == "register")));
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([Bind(Prefix = "Password")] ChangePasswordViewModel form)
    {
        if (await users.GetUserAsync(User) is not { } user) return Challenge();
        if (ModelState.IsValid && form.CurrentPassword == form.NewPassword)
            ModelState.AddModelError("Password.NewPassword", "Choose a password different from your current one.");
        if (ModelState.IsValid)
        {
            var result = await users.ChangePasswordAsync(user, form.CurrentPassword, form.NewPassword);
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code == nameof(IdentityErrorDescriber.PasswordMismatch) ? "Password.CurrentPassword" : "Password.NewPassword", error.Description);
        }
        if (!ModelState.IsValid) return View(Page(user, "password", false));
        await signIn.RefreshSignInAsync(user);
        TempData["Saved"] = "Your password was changed securely.";
        return RedirectToAction(nameof(Index), new { view = "password" });
    }

    private SettingsViewModel Page(AppUser? user, string? view, bool policy) => new()
    {
        View = Views.Contains(view) ? view! : "home", Policy = policy, Email = user?.Email ?? "",
        Role = User.IsInRole("Admin") ? "admin" : User.IsInRole("IndividualProvider") || User.IsInRole("CompanyProvider") ? "provider" : IsClient ? "client" : ""
    };
}
