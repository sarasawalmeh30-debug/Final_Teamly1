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
public sealed class ClientsController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records) : AdminController(users)
{
    public async Task<IActionResult> Index()
    {
        var clients = await records.Clients();
        var projects = (await records.Projects()).ToLookup(x => x.ClientId);
        var requests = (await db.ProjectRequests.AsNoTracking().GroupBy(x => x.Project.ClientUserId)
            .Select(x => new { x.Key, Count = x.Count() }).ToListAsync()).ToDictionary(x => x.Key, x => x.Count);
        var payments = await records.Payments();
        var projectOwner = projects.SelectMany(x => x).ToDictionary(x => x.Id, x => x.ClientId);
        var paid = payments.ToLookup(x => projectOwner.GetValueOrDefault(x.ProjectId));
        return View(new ClientsPageViewModel(clients.Select(client => new ClientListItem(client, projects[client.Id].Count(),
            requests.GetValueOrDefault(client.Id), AdminRecords.Paid(paid[client.Id]))).ToList(),
            clients.Sum(x => projects[x.Id].Count()), AdminRecords.Paid(payments)));
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        if ((await records.Clients(id)).SingleOrDefault() is not { } client) return NotFound();
        var projects = await records.Projects(db.Projects.Where(x => x.ClientUserId == id));
        var requests = await records.Requests(db.ProjectRequests.Where(x => x.Project.ClientUserId == id));
        var payments = await records.Payments(db.Payments.Where(x => x.Project.ClientUserId == id));
        var reviews = await db.Reviews.AsNoTracking().Where(x => x.ReviewerUserId == id).OrderByDescending(x => x.CreatedAt)
            .Select(x => new ReviewRow(x.Id, x.Rating, x.Comment, x.CreatedAt, x.Project.Name, x.Reviewer.DisplayName, x.Reviewer.Email,
                x.Provider.DisplayBusinessName, x.Provider.ServiceCategory)).ToListAsync();
        var first = projects.Select(x => new ActivityRow(x.Created, "Project created", x.Name))
            .Concat(reviews.Select(x => new ActivityRow(x.CreatedAt, "Review submitted", $"{x.Project} · {x.Rating}/5")))
            .Prepend(new ActivityRow(client.Created, "Client registered", client.Name));
        return PartialView("_Details", new ClientDetailsViewModel(client, projects, requests, payments,
            AdminRecords.Activity(first, requests, payments, x => $"{x.Project} · {x.Provider}"), reviews, await records.Meetings(id)));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id) => (await records.Clients(id)).SingleOrDefault() is { } client
        ? PartialView("_Edit", new EditAccountViewModel { Id = client.Id, DisplayName = client.Name, Email = client.Email ?? "", Status = client.Status })
        : NotFound();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, EditAccountViewModel form)
    {
        var client = await Users.FindByIdAsync(id);
        if (client is null || !await Users.IsInRoleAsync(client, "Client")) return NotFound();
        if (!ModelState.IsValid || !await ChangeEmail(client, form.Email.Trim())) return Refused(() => PartialView("_Edit", form));
        client.DisplayName = form.DisplayName.Trim();
        await Users.SetLockoutEnabledAsync(client, true);
        await Users.SetLockoutEndDateAsync(client, form.Status == "active" ? null : DateTimeOffset.MaxValue);
        return RedirectToAction(nameof(Index), new { open = id });
    }
}
