using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Controllers;

/// <summary>What the client, provider and company pages share. Each page states who may open it.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class PageController : Controller
{
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    /// <summary>Sara and the live parts of a page run the same form actions and need data instead of a page.</summary>
    protected bool WantsData => Request.Headers.Accept.ToString().Contains("application/json");

    protected string FormErrors => string.Join(" ", ModelState.Values.SelectMany(x => x.Errors)
        .Select(x => x.ErrorMessage).Where(x => x.Length > 0).Distinct());

    protected IActionResult Refused(Func<IActionResult> page) => WantsData ? Conflict(new { error = FormErrors }) : page();
    protected IActionResult Done(Func<IActionResult> page, object? data = null) => WantsData ? Ok(data ?? new { }) : page();
}
