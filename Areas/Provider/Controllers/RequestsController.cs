using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

public sealed class RequestsController(TeamlyDbContext db, ProviderWorkspace workspace, ProjectWorkflowService workflow) : ProviderController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? requestId, string? tab)
    {
        if (await Load() is not { } page) return NotFound();
        var open = page.Rows.FirstOrDefault(x => x.Id == requestId);
        return View(page with { Open = open?.Id, Tab = open?.Tab ?? (tab is "previous" or "expired" ? tab : "new") });
    }

    /// <summary>Accepts or rejects a request. A rejection needs a reason, because the client receives it.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, bool accept, [StringLength(300, ErrorMessage = "Keep the reason within 300 characters.")] string? reason)
    {
        if (!accept && string.IsNullOrWhiteSpace(reason)) ModelState.AddModelError(nameof(reason), "Write the reason before rejecting this request.");
        if (ModelState.IsValid)
            try
            {
                await workflow.DecideAsync(UserId, id, accept, reason);
                return Done(() =>
                {
                    TempData["Answer"] = accept ? "Request accepted. The client has been notified." : "Request rejected. The client received your reason.";
                    return RedirectToAction(nameof(Index));
                });
            }
            catch (KeyNotFoundException) { return NotFound(new { error = "Request not found." }); }
            catch (InvalidOperationException error) { ModelState.AddModelError("", error.Message); }
        if (WantsData) return Conflict(new { error = FormErrors });
        if (await Load() is not { } page || page.Rows.FirstOrDefault(x => x.Id == id) is not { } request) return NotFound();
        var refusedReason = ModelState[nameof(reason)]?.Errors.FirstOrDefault()?.ErrorMessage;
        return View(nameof(Index), page with
        {
            Open = id, Tab = request.Tab, Reason = reason, ReasonError = refusedReason, Error = refusedReason is null ? FormErrors : null
        });
    }

    private async Task<RequestsPageViewModel?> Load()
    {
        var provider = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId).Select(x => new { x.Id, x.ProviderType }).SingleOrDefaultAsync();
        return provider is null ? null : new(await workspace.Requests(UserId), provider.ProviderType == "Company", await workspace.Plan(provider.Id));
    }
}
