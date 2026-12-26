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
public sealed class ReviewsController(TeamlyDbContext db, UserManager<AppUser> users) : AdminController(users)
{
    public async Task<IActionResult> Index() => View(await db.Reviews.AsNoTracking().OrderByDescending(x => x.CreatedAt)
        .Select(x => new ReviewRow(x.Id, x.Rating, x.Comment, x.CreatedAt, x.Project.Name, x.Reviewer.DisplayName, x.Reviewer.Email,
            x.Provider.DisplayBusinessName, x.Provider.Category != null ? x.Provider.Category.Name : x.Provider.ServiceCategory)).ToListAsync());
}
