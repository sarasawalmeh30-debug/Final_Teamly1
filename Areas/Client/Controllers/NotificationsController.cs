using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Authorize(Roles = "Client")]
public sealed class NotificationsController(TeamlyDbContext db) : ClientController
{
    private const int PageSize = 15;
    private IQueryable<Notification> Mine => db.Notifications.Where(x => x.UserId == UserId);

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        var total = await Mine.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pages);
        var rows = await Mine.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(x => new NotificationItem(x.Id, x.Kind, x.Title, x.Body, x.Link, x.CreatedAt, x.ReadAt != null)).ToListAsync();
        return View(new NotificationsPageViewModel(rows, page, pages, total, await Mine.CountAsync(x => x.ReadAt == null), PageSize));
    }

    /// <summary>The number on the bell in the side menu.</summary>
    [HttpGet]
    public async Task<IActionResult> Unread() => Json(new { unread = await Mine.CountAsync(x => x.ReadAt == null) });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id, int page = 1) =>
        await MarkRead(id) is null ? NotFound() : RedirectToAction(nameof(Index), new { page });

    /// <summary>Marks the notification as read and goes to the page it is about.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(int id) => await MarkRead(id) is not { } x ? NotFound()
        : LocalRedirect(new NotificationItem(x.Id, x.Kind, x.Title, x.Body, x.Link, x.CreatedAt, true).Action.Url);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll(int page = 1)
    {
        await Mine.Where(x => x.ReadAt == null).ExecuteUpdateAsync(x => x.SetProperty(n => n.ReadAt, DateTime.UtcNow));
        return Done(() => RedirectToAction(nameof(Index), new { page }));
    }

    private async Task<Notification?> MarkRead(int id)
    {
        if (await Mine.SingleOrDefaultAsync(x => x.Id == id) is not { } notification) return null;
        notification.ReadAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return notification;
    }
}
