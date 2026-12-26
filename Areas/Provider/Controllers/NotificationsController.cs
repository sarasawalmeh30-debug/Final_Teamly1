using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Provider.Controllers;

public sealed class NotificationsController(TeamlyDbContext db) : ProviderController
{
    private const int PageSize = 15;
    private IQueryable<Notification> Mine => db.Notifications.Where(x => x.UserId == UserId);

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        var total = await Mine.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pages);
        var rows = await Mine.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(x => new ProviderNotice(x.Id, x.Kind, x.Title, x.Body, x.Link, x.CreatedAt, x.ReadAt != null)).ToListAsync();
        return View(new NoticesPageViewModel(rows, page, pages, total, await Mine.CountAsync(x => x.ReadAt == null)));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id, int page = 1)
    {
        if (await Mine.SingleOrDefaultAsync(x => x.Id == id) is not { } notice) return NotFound();
        notice.ReadAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Done(() => RedirectToAction(nameof(Index), new { page }));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll(int page = 1)
    {
        await Mine.Where(x => x.ReadAt == null).ExecuteUpdateAsync(x => x.SetProperty(n => n.ReadAt, DateTime.UtcNow));
        return Done(() => RedirectToAction(nameof(Index), new { page }));
    }
}
