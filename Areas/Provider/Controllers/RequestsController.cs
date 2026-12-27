using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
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

    /// <summary>Sends a check-in to the admins' contact messages. A concern or a call for help needs a message.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(CheckInForm form)
    {
        if (await Load() is not { } page) return NotFound();
        if (form.Mood is null || !CheckInForm.Moods.TryGetValue(form.Mood, out var subject)) return BadRequest();
        var text = form.Message?.Trim() ?? "";
        var project = page.Projects.FirstOrDefault(x => x.ProjectId == form.ProjectId);
        if (form.ProjectId is not null && project is null) ModelState.AddModelError(nameof(form.ProjectId), "Choose one of your projects.");
        if (text.Length == 0 && form.Mood != "going-well") ModelState.AddModelError(nameof(form.Message), "Write what happened so we can help.");
        if (!ModelState.IsValid) return View(nameof(Index), page with { CheckIn = form, CheckInError = FormErrors });

        var sender = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId)
            .Select(x => new { x.DisplayBusinessName, Email = db.Users.Where(u => u.Id == UserId).Select(u => u.Email).FirstOrDefault() }).SingleAsync();
        var message = new ContactMessage
        {
            Name = sender.DisplayBusinessName is { Length: > 120 } name ? name[..120] : sender.DisplayBusinessName, Email = sender.Email ?? "", Subject = subject,
            Body = (text.Length > 0 ? text : subject + ".") + (project is null ? "" : $"\n\nProject: {project.Project} #{project.ProjectId} | Client: {project.Client}"),
            Source = "Project Check-In", SubmittedAt = DateTime.UtcNow
        };
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.ContactMessages.Add(message);
        await db.SaveChangesAsync();
        // Good news waits in the list. The other two also reach the admins' notifications.
        if (form.Mood != "going-well")
        {
            var admins = await (from role in db.Roles join link in db.UserRoles on role.Id equals link.RoleId
                where role.Name == "Admin" select link.UserId).Distinct().ToListAsync();
            db.Notifications.AddRange(admins.Select(admin => new Notification
            {
                UserId = admin, Kind = "contact", Title = "New Contact Us message",
                Body = $"Contact message #{message.Id} from {message.Email}: {message.Subject}", CreatedAt = message.SubmittedAt
            }));
            await db.SaveChangesAsync();
        }
        await transaction.CommitAsync();
        TempData["CheckIn"] = form.Mood == "going-well" ? "Thank you! We're glad it's going well." : "Your message reached the TEAMLY team. We'll reply to your email.";
        return RedirectToAction(nameof(Index), null, null, "checkin");
    }

    private async Task<RequestsPageViewModel?> Load()
    {
        var provider = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId).Select(x => new { x.Id, x.ProviderType }).SingleOrDefaultAsync();
        return provider is null ? null : new(await workspace.Requests(UserId), provider.ProviderType == "Company", await workspace.Plan(provider.Id));
    }
}
