using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TEAMLY.Web.Areas.Company.Models;
using TEAMLY.Web.Controllers;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Company.Controllers;

/// <summary>Employees open this page from an emailed link. The secret in the link decides what they can see.</summary>
[Area("Company")]
[AllowAnonymous]
public sealed class EmployeeReviewController(CompanyTeam team) : PageController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? token, CancellationToken ct) => await Page(token, TempData["Answer"] as string, false, ct);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(string? token, bool accept, CancellationToken ct)
    {
        if (await team.Invitation(token, ct) is not { } row) return await Page(token, null, false, ct);
        try
        {
            TempData["Answer"] = await team.Answer(row, accept, ct)
                ? "Your approval is saved. Everyone on the selected team has approved; the company owner has been notified."
                : $"Your response is saved as {row.Status}. The company owner has been notified.";
            return RedirectToAction(nameof(Index), new { token });
        }
        catch (InvalidOperationException error) { return await Page(token, error.Message, true, ct); }
    }

    private async Task<IActionResult> Page(string? token, string? message, bool failed, CancellationToken ct)
    {
        // The link is a secret, so other sites never receive it as the referring address.
        Response.Headers["Referrer-Policy"] = "no-referrer";
        const string intro = "Opening your secure project invitation.";
        if (string.IsNullOrWhiteSpace(token))
            return View(nameof(Index), new EmployeeReviewViewModel("", "Invitation link is missing", intro) { Message = "Open the review button from the email invitation.", Error = true });
        var row = await team.Invitation(token, ct);
        if (row is null || row.TokenExpiresAt <= DateTime.UtcNow)
            return View(nameof(Index), new EmployeeReviewViewModel(token, "Invitation unavailable", intro) { Message = "This review link is invalid or expired.", Error = true });
        return View(nameof(Index), new EmployeeReviewViewModel(token, row.Request.Project.Name,
            $"Hello {row.Employee.Name}. {row.Request.Provider.DisplayBusinessName} invited you to review this client request.")
        {
            Assignment = row, Open = row.Status == "Pending", Error = failed,
            Message = message ?? (row.Status == "Pending" ? null : $"Your response has already been recorded: {row.Status}.")
        });
    }
}
