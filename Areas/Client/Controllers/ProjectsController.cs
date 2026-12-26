using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Changes to a client's own projects. Sara runs these after the client confirms.</summary>
[Authorize(Roles = "Client")]
public sealed class ProjectsController(TeamlyDbContext db, ProjectWorkflowService workflow) : ClientController
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction("Index", "Tracking");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectFormViewModel form)
    {
        if (!ModelState.IsValid) return Back(FormErrors);
        var project = new Project { ClientUserId = UserId, Status = ProjectStatus.Open };
        await Fill(project, form);
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return Done(() => RedirectToAction("Index", "Marketplace"), new { id = project.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectFormViewModel form)
    {
        if (await db.Projects.SingleOrDefaultAsync(x => x.Id == id && x.ClientUserId == UserId) is not { } project) return NotFound(new { error = "Project was not found." });
        if (project.Status is ProjectStatus.Completed or ProjectStatus.Cancelled) return Back("Closed projects cannot be edited.", id);
        if (!ModelState.IsValid) return Back(FormErrors, id);
        await Fill(project, form);
        project.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Done(() => RedirectToAction("Index", "Tracking", new { projectId = id }));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        try { await workflow.CancelAsync(UserId, id); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Project was not found." }); }
        catch (InvalidOperationException error) { return Back(error.Message, id); }
        return Done(() => RedirectToAction("Index", "Tracking", new { projectId = id }));
    }

    /// <summary>Holds the time and sends one request on an existing project.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendRequest(int id, SendRequestViewModel form)
    {
        if (!ModelState.IsValid) return Back(FormErrors, id);
        try
        {
            var hold = await workflow.HoldAsync(UserId, form.ProviderId, form.StartsAt, form.DurationHours);
            var request = await workflow.RequestAsync(UserId, id, form.ProviderId, form.Message, hold.Id, form.StartsAt, form.DurationHours,
                form.OfferId, form.DeliveryLocation, form.DeliveryNotes, form.PackageCount);
            return Done(() => RedirectToAction("Index", "Tracking", new { projectId = id, requestId = request.Id }), new { id = request.Id });
        }
        catch (KeyNotFoundException error) { return NotFound(new { error = error.Message }); }
        catch (InvalidOperationException error) { return Back(error.Message, id); }
        catch (DbUpdateException) { return Back("A request for this provider already exists on this project.", id); }
    }

    private async Task Fill(Project project, ProjectFormViewModel form)
    {
        var name = form.ServiceCategory.Trim();
        var category = await db.ServiceCategories.FirstOrDefaultAsync(x => x.Name == name || x.Slug == name);
        project.Name = form.Name.Trim(); project.Description = form.Description?.Trim(); project.Location = form.Location.Trim();
        project.ServiceCategory = category?.Name ?? name; project.ServiceCategoryId = category?.Id;
        project.Budget = form.Budget; project.EventDate = form.EventDate?.ToUniversalTime();
    }

    private IActionResult Back(string error, int? projectId = null)
    {
        if (WantsData) return Conflict(new { error });
        TempData["Message"] = error;
        return RedirectToAction("Index", "Tracking", new { projectId });
    }
}
