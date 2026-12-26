using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Authorize(Roles = "Client")]
public sealed class TrackingController(TeamlyDbContext db, ClientTracking tracking, ClientTeam team, ProjectWorkflowService workflow) : ClientController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? projectId, int? requestId)
    {
        var page = await tracking.Load(UserId, projectId, requestId);
        return View(TempData["Message"] is string message ? page with { Message = message } : page);
    }

    /// <summary>Sends the picked replacement after a provider declined or did not answer.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int projectId, int? requestId)
    {
        if ((await team.Selections(projectId)).FirstOrDefault() is not { } pick)
        {
            TempData["Message"] = "Choose a provider and a time first.";
            return RedirectToAction(nameof(Index), new { projectId, requestId });
        }
        try
        {
            var hold = await workflow.HoldAsync(UserId, pick.ProviderProfileId, pick.ScheduledFor, pick.DurationHours);
            var request = await workflow.RequestAsync(UserId, projectId, pick.ProviderProfileId,
                $"Request for {Show.Day(pick.ScheduledFor)} at {Show.Time(pick.ScheduledFor)}", hold.Id, pick.ScheduledFor,
                pick.DurationHours, pick.OfferId, pick.DeliveryLocation, pick.DeliveryNotes, pick.PackageCount, pick);
            requestId = request.Id;
            TempData["Message"] = $"Request sent to {pick.Provider.DisplayBusinessName}. Waiting for a response.";
            db.TeamSelections.Remove(pick);
            await db.SaveChangesAsync();
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException) { TempData["Message"] = error.Message; }
        catch (DbUpdateException) { TempData["Message"] = "A request for this provider already exists on this project."; }
        return RedirectToAction(nameof(Index), new { projectId, requestId });
    }
}
