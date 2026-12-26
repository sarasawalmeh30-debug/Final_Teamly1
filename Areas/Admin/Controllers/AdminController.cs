using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Admin.Controllers;

/// <summary>Shared rules for the admin pages: admin accounts only, and never cached.</summary>
[Area("Admin")]
[Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminController(UserManager<AppUser> users) : Controller
{
    protected UserManager<AppUser> Users => users;
    protected string UserId => users.GetUserId(User)!;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ViewData["AdminName"] = (await users.GetUserAsync(User))?.DisplayName is { Length: > 0 } name ? name : "Admin";
        await next();
    }

    /// <summary>Sara runs the same form actions and needs the reason as data instead of a page.</summary>
    protected bool FromAssistant => Request.Headers.Accept.ToString().Contains("application/json");

    protected IActionResult Refused(Func<IActionResult> page) => FromAssistant
        ? Conflict(new { error = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage)) })
        : page();

    /// <summary>Changes the sign-in email. Adds a form error and returns false when it cannot.</summary>
    protected async Task<bool> ChangeEmail(AppUser user, string email)
    {
        // Setting an email clears its confirmation, so leave an unchanged one alone.
        if (string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase)) return true;
        var duplicate = await users.FindByEmailAsync(email);
        if (duplicate is not null && duplicate.Id != user.Id)
        {
            ModelState.AddModelError("Email", "That email address is already assigned to another account.");
            return false;
        }
        var previousUserName = user.UserName;
        var result = await users.SetUserNameAsync(user, email);
        if (result.Succeeded)
        {
            result = await users.SetEmailAsync(user, email);
            if (!result.Succeeded) await users.SetUserNameAsync(user, previousUserName);
        }
        foreach (var error in result.Errors) ModelState.AddModelError("Email", error.Description);
        return result.Succeeded;
    }
}
