using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Admin.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ImportantController(TeamlyDbContext db) : Controller
{
    private IQueryable<Notification> Inbox()
    {
        var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.Notifications.Where(n => n.UserId == user && n.Kind == WorkflowNotices.Important);
    }

    public async Task<IActionResult> Index()
    {
        var notices = await Inbox().AsNoTracking().OrderByDescending(n => n.Id).ToListAsync();
        var ids = notices.Select(AgreementId).ToList();
        var reports = await db.IssueReports.AsNoTracking().Include(r => r.Messages.OrderBy(m => m.Id))
            .Where(r => ids.Contains(r.AgreementId)).ToDictionaryAsync(r => r.AgreementId);
        var parties = await db.Set<Agreement>().AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new ReportParties(a.Id,
            a.Booking.Request.Project.Client.DisplayName, a.Booking.Request.Project.Client.Email, a.Booking.Request.Provider.DisplayBusinessName,
            a.Booking.Request.Provider.User.DisplayName, a.Booking.Request.Provider.Representative, a.Booking.Request.Provider.User.Email)).ToDictionaryAsync(x => x.AgreementId);
        var order = new[] { "New", "In review", "Resolved" };
        return View(notices.Select(n => new ImportantReport(n, AgreementId(n), reports.GetValueOrDefault(AgreementId(n)), parties.GetValueOrDefault(AgreementId(n))))
            .OrderBy(r => Array.IndexOf(order, r.Status)).ThenByDescending(r => r.Notice.Id).ToList());
    }

    // The report link always ends with the agreement that the client objected to.
    private static int AgreementId(Notification notice) =>
        int.TryParse(notice.Link?.Split("agreement=").Last(), out var id) ? id : 0;

    public async Task<IActionResult> Count() => Json(new {
        unread = await Inbox().CountAsync(n => n.ReadAt == null),
        latest = await Inbox().MaxAsync(n => (int?)n.Id) ?? 0
    });

    /// <summary>Marks a report as read and shows every admin that it is being handled.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id)
    {
        var notice = await Inbox().SingleOrDefaultAsync(n => n.Id == id);
        if (notice == null) return NotFound();
        await Open(notice);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Sends a message about the report to the client, the provider or both.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Message(ReportMessageForm form) => Send(form.Id, form.Audience, form.Body, false);

    /// <summary>Closes the report and tells both parties how it was settled.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Resolve(ReportResolutionForm form) => Send(form.Id, "Both", form.Body, true);

    private async Task<IActionResult> Send(int id, string audience, string body, bool resolution)
    {
        var notice = await Inbox().SingleOrDefaultAsync(n => n.Id == id);
        if (notice == null) return NotFound();
        var agreementId = AgreementId(notice);
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(body))
        {
            TempData["Error"] = "Write a message of up to 1000 characters and choose who receives it.";
            return RedirectToAction(nameof(Index), new { open = agreementId });
        }
        var booking = await db.Bookings.Include(b => b.Request.Project).Include(b => b.Request.Provider)
            .SingleOrDefaultAsync(b => b.Agreements.Any(a => a.Id == agreementId));
        if (booking == null) return NotFound();
        var report = await Open(notice);
        if (report.Status == "Resolved")
        {
            TempData["Error"] = "This report is already resolved.";
            return RedirectToAction(nameof(Index), new { open = agreementId });
        }
        body = body.Trim();
        report.Messages.Add(new IssueMessage
        {
            SenderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!, Sender = "Admin", Audience = audience, Body = body, Resolution = resolution
        });
        if (resolution)
        {
            report.Status = "Resolved";
            report.ResolvedAt = DateTime.UtcNow;
        }
        var title = (resolution ? "Report resolved · " : "Message from TEAMLY · ") + $"{booking.Request.Project.Name} · #{booking.Id}";
        if (title.Length > 240) title = title[..240];
        var link = $"/Bookings/Details/{booking.Id}#messages";
        if (audience != "Provider") WorkflowNotices.Add(db, booking.Request.Project.ClientUserId, title, body, link);
        if (audience != "Client") WorkflowNotices.Add(db, booking.Request.Provider.UserId, title, body, link);
        await db.SaveChangesAsync();
        TempData["ReportSaved"] = resolution ? "Report resolved. Both parties were notified." : "Message sent.";
        return RedirectToAction(nameof(Index), new { open = agreementId });
    }

    private async Task<IssueReport> Open(Notification notice)
    {
        notice.ReadAt ??= DateTime.UtcNow;
        var agreementId = AgreementId(notice);
        var report = await db.IssueReports.Include(r => r.Messages).SingleOrDefaultAsync(r => r.AgreementId == agreementId);
        if (report == null && await db.Set<Agreement>().AnyAsync(a => a.Id == agreementId))
            db.IssueReports.Add(report = new IssueReport { AgreementId = agreementId });
        return report ?? new IssueReport();
    }
}
