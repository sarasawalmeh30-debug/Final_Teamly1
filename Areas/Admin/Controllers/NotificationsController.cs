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
public sealed class NotificationsController(TeamlyDbContext db, UserManager<AppUser> users) : AdminController(users)
{
    private static readonly string[] Kinds = ["registration", "feedback", "zoom", "contact"];

    // An admin sees everyone's notifications. Reading one must not mark it as read for its owner.
    private IQueryable<Notification> Unread => db.Notifications.Where(x => x.ReadAt == null &&
        !db.AdminNotificationReads.Any(r => r.NotificationId == x.Id && r.AdminUserId == UserId));

    public async Task<IActionResult> Index()
    {
        var unread = (await Unread.Select(x => x.Id).ToListAsync()).ToHashSet();
        var rows = await db.Notifications.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Kind, x.Title, Actor = x.User.DisplayName, x.Body, x.CreatedAt, x.Link }).ToListAsync();
        return View(rows.Select(x => new NotificationRow(x.Id, Kinds.Contains(x.Kind) ? x.Kind : "activity", Show.Or(x.Title.Replace("· sandbox", "· paid"), "TEAMLY activity"),
            Show.Or(x.Actor, "TEAMLY user"), Show.Or(x.Body, "Activity recorded."), x.CreatedAt,
            x.Link ?? (x.Kind == "registration" ? "/Admin/Approvals/Index" : null), !unread.Contains(x.Id))).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id)
    {
        if (!await db.Notifications.AnyAsync(x => x.Id == id)) return NotFound();
        await MarkRead(Unread.Where(x => x.Id == id));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll()
    {
        await MarkRead(Unread);
        return RedirectToAction(nameof(Index));
    }

    private async Task MarkRead(IQueryable<Notification> source)
    {
        foreach (var notice in await source.ToListAsync())
            if (notice.UserId == UserId) notice.ReadAt = DateTime.UtcNow;
            else db.AdminNotificationReads.Add(new AdminNotificationRead { AdminUserId = UserId, NotificationId = notice.Id });
        await db.SaveChangesAsync();
    }
}
