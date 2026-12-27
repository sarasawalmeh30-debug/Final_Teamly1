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
public sealed class ProvidersController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records) : AdminController(users)
{
    public async Task<IActionResult> Index()
    {
        var providers = await records.Providers();
        var projects = await records.Projects();
        return View(new ProvidersPageViewModel(providers.Select(x => new ProviderListItem(x, projects.Count(p => p.ProviderIds.Contains(x.Id)))).ToList(),
            projects.Count(x => x.ProviderIds.Length > 0)));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if ((await records.Providers(id)).SingleOrDefault() is not { } provider) return NotFound();
        var (description, userId) = await db.ProviderProfiles.Where(x => x.Id == id).Select(x => ValueTuple.Create(x.Description, x.UserId)).SingleAsync();
        var employees = (await db.CompanyEmployees.AsNoTracking().Where(x => x.CompanyProviderProfileId == id).OrderBy(x => x.Id).Select(x => new
        {
            x.Name, x.Email, x.Position, x.IsActive,
            Work = x.RequestAssignments.OrderBy(a => a.Id).Select(a => new
            {
                Project = a.Request.Project.Name, Client = a.Request.Project.Client.DisplayName, a.Request.Project.ServiceCategory, a.Status,
                RequestStatus = a.Request.Status, a.InvitationEmailSent, a.Request.ScheduledFor, a.Request.Project.EventDate
            }).ToList()
        }).ToListAsync()).Select(x => new EmployeeRow(x.Name, x.Email, x.Position, x.IsActive, x.Work.Select(w => new EmployeeWork(w.Project, w.Client,
            w.ServiceCategory, w.Status, w.RequestStatus.ToString(), w.InvitationEmailSent, w.ScheduledFor ?? w.EventDate)).ToList())).ToList();
        return PartialView("_Details", new ProviderDetailsViewModel(provider, description, employees,
            await records.Projects(db.Projects.Where(x => x.Requests.Any(r => r.ProviderProfileId == id))),
            await records.Requests(db.ProjectRequests.Where(x => x.ProviderProfileId == id)),
            await records.Payments(db.Payments.Where(x => x.Project.Requests.Any(r => r.ProviderProfileId == id))),
            await records.Subscriptions(id),
            await db.Reviews.AsNoTracking().Where(x => x.ProviderProfileId == id).OrderByDescending(x => x.CreatedAt)
                .Select(x => new ReviewRow(x.Id, x.Rating, x.Comment, x.CreatedAt, x.Project.Name, x.Reviewer.DisplayName, x.Reviewer.Email,
                    x.Provider.DisplayBusinessName, x.Provider.ServiceCategory)).ToListAsync(),
            await records.Meetings(userId)));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id) => (await records.Providers(id)).SingleOrDefault() is { } provider
        ? PartialView("_Edit", new EditAccountViewModel { Id = id.ToString(), DisplayName = provider.Name, Email = provider.Email ?? "", Status = provider.Status })
        : NotFound();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditAccountViewModel form)
    {
        var provider = await db.ProviderProfiles.Include(x => x.User).SingleOrDefaultAsync(x => x.Id == id);
        if (provider is null) return NotFound();
        if (form.Status == "active" && provider.ApprovalStatus != "Approved")
            ModelState.AddModelError("Status", "Use Provider Approvals to review this account.");
        if (!ModelState.IsValid || !await ChangeEmail(provider.User, form.Email.Trim())) return Refused(() => PartialView("_Edit", form));
        provider.DisplayBusinessName = form.DisplayName.Trim();
        provider.IsActive = form.Status == "active";
        if (!provider.IsActive) provider.ApprovalStatus = "Suspended";
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index), new { open = id });
    }
}
