using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Authorize(Roles = "Client")]
public sealed class ReviewsController(TeamlyDbContext db, ProjectWorkflowService workflow) : ClientController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? projectId, bool rated = false) => View(await Page(projectId, rated));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReviewFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            if (!await db.Projects.AnyAsync(x => x.Id == form.ProjectId && x.ClientUserId == UserId && x.Status == ProjectStatus.Completed)
                || !await db.ProjectRequests.AnyAsync(x => x.ProjectId == form.ProjectId && x.ProviderProfileId == form.ProviderProfileId && x.Status == RequestStatus.Accepted))
                ModelState.AddModelError("", "Only your completed projects can be reviewed.");
            else if (await db.Reviews.AnyAsync(x => x.ProjectId == form.ProjectId && x.ProviderProfileId == form.ProviderProfileId))
                ModelState.AddModelError("", "This project has already been reviewed.");
        }
        if (!ModelState.IsValid) return await Again(form.ProjectId, form.ProviderProfileId, form);
        db.Reviews.Add(new Review { ProjectId = form.ProjectId, ProviderProfileId = form.ProviderProfileId, ReviewerUserId = UserId, Rating = form.Rating, Comment = form.Comment.Trim() });
        await db.SaveChangesAsync();
        return Done(() => RedirectToAction(nameof(Index)));
    }

    /// <summary>Closes a finished project so its providers can be reviewed.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int projectId, int? providerId)
    {
        try { await workflow.CompleteAsync(UserId, projectId); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Project was not found." }); }
        catch (InvalidOperationException error)
        {
            ModelState.AddModelError("", error.Message);
            return await Again(projectId, providerId, new());
        }
        return Done(() => RedirectToAction(nameof(Index)));
    }

    private async Task<IActionResult> Again(int projectId, int? providerId, ReviewFormViewModel form)
    {
        if (WantsData) return Conflict(new { error = FormErrors });
        return View(nameof(Index), await Page(null, false) with { Open = $"{projectId}-{providerId}", Form = form });
    }

    private async Task<ReviewsPageViewModel> Page(int? projectId, bool rated)
    {
        var rows = await db.ProjectRequests.AsNoTracking()
            .Where(x => x.Project.ClientUserId == UserId && x.Status == RequestStatus.Accepted)
            .OrderByDescending(x => x.Project.UpdatedAt).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.ProjectId, x.Project.Name, x.Project.Status, x.Project.EventDate, x.ProviderProfileId, x.Provider.DisplayBusinessName,
                Service = x.Provider.Category != null ? x.Provider.Category.Name : x.Provider.ServiceCategory,
                Review = db.Reviews.Where(r => r.ProjectId == x.ProjectId && r.ProviderProfileId == x.ProviderProfileId).Select(r => new { r.Rating, r.Comment }).FirstOrDefault()
            }).ToListAsync();
        var items = rows.Select(x => new ReviewItem(x.ProjectId, x.Name, x.Status == ProjectStatus.Completed, x.EventDate, x.ProviderProfileId,
            string.IsNullOrWhiteSpace(x.DisplayBusinessName) ? "Provider" : x.DisplayBusinessName, x.Service, x.Review?.Rating, x.Review?.Comment)).ToList();
        var projects = items.Select(x => (x.ProjectId, x.Project)).Distinct().ToList();
        if (projects.All(x => x.ProjectId != projectId)) projectId = null;
        return new(items.Where(x => (projectId is null || x.ProjectId == projectId) && (!rated || x.Rating != null)).ToList(), items.Count, projects, projectId, rated);
    }
}
