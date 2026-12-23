using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ImportantController(TeamlyDbContext db) : Controller
{
    private IQueryable<TEAMLY.Web.Models.Notification> Inbox()
    {
        var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.Notifications.Where(n => n.UserId == user && n.Kind == WorkflowNotices.Important);
    }

    public async Task<IActionResult> Index() => View(await Inbox().AsNoTracking()
        .OrderByDescending(n => n.ReadAt == null).ThenByDescending(n => n.Id).ToListAsync());

    public async Task<IActionResult> Count() => Json(new {
        unread = await Inbox().CountAsync(n => n.ReadAt == null),
        latest = await Inbox().MaxAsync(n => (int?)n.Id) ?? 0
    });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id)
    {
        var notice = await Inbox().SingleOrDefaultAsync(n => n.Id == id);
        if (notice == null) return NotFound();
        notice.ReadAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
