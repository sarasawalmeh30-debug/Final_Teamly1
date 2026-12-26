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
public sealed class DashboardController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records) : AdminController(users)
{
    public async Task<IActionResult> Index() => View(new DashboardViewModel((string)ViewData["AdminName"]!,
        await db.ServiceCategories.Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => x.Name).ToListAsync(),
        await records.Clients(), await records.Providers(), await records.Projects(), await records.Requests(), await records.Payments(), await records.Subscriptions(),
        await db.Notifications.Where(x => x.Kind == "contact").Select(x => new ContactNotice(x.Kind, x.ReadAt)).ToListAsync()));
}
