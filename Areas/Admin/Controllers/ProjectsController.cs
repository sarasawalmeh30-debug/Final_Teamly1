using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Admin.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class ProjectsController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records) : AdminController(users)
{
    private IQueryable<FollowedProject> Followed => db.FollowedProjects.Where(x => x.AdminUserId == UserId);

    public async Task<IActionResult> Index()
    {
        var followed = (await Followed.Select(x => x.ProjectId).ToListAsync()).ToHashSet();
        return View(new ProjectsPageViewModel((await records.Projects()).Select(x => new ProjectListItem(x, followed.Contains(x.Id))).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if ((await records.Projects(db.Projects.Where(x => x.Id == id))).SingleOrDefault() is not { } project) return NotFound();
        var requests = await records.Requests(db.ProjectRequests.Where(x => x.ProjectId == id));
        var payments = await records.Payments(db.Payments.Where(x => x.ProjectId == id));
        var provider = project.ProviderIds.Length == 0 ? null : (await records.Providers(project.ProviderIds[0])).Single();
        return PartialView("_Details", new ProjectDetailsViewModel(project, await Followed.AnyAsync(x => x.ProjectId == id), provider?.Type, provider?.Email,
            requests, payments, AdminRecords.Activity([new ActivityRow(project.Created, "Project created", project.Name)], requests, payments, x => x.Provider)));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Follow(int id)
    {
        if (!await db.Projects.AnyAsync(x => x.Id == id)) return NotFound();
        var row = await Followed.SingleOrDefaultAsync(x => x.ProjectId == id);
        if (row is null) db.FollowedProjects.Add(new FollowedProject { AdminUserId = UserId, ProjectId = id });
        else db.FollowedProjects.Remove(row);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
