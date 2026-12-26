using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
public class ApprovalsController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.ProviderProfiles.AsNoTracking()
        .Include(p => p.User).Include(p => p.Portfolio).Include(p => p.Offers).AsSplitQuery()
        .OrderByDescending(p => p.Offers.Any(o => o.State == "Pending")).ThenByDescending(p => p.Id).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, int revision, string previous, string decision, string? reason)
    {
        if (decision is not ("Approved" or "Rejected" or "Changes Requested" or "Suspended")
            || decision != "Approved" && string.IsNullOrWhiteSpace(reason) || reason?.Length > 700)
            return BadRequest("Enter a reason for this decision.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockProviderSchedule(id);
        var p = await db.ProviderProfiles.Include(p => p.User).Include(p => p.Offers).SingleAsync(p => p.Id == id);
        var pending = p.Offers.Where(o => o.State == "Pending").ToList();
        if (p.ApprovalStatus != previous || revision != pending.Select(o => o.Id).DefaultIfEmpty().Max()
            || pending.Count == 0 && decision != "Suspended" && p.ApprovalStatus != "Suspended")
            return Conflict("Refresh to check the latest submission.");
        if (decision != "Suspended")
        {
            foreach (var offer in pending)
            {
                if (decision == "Approved")
                    foreach (var old in p.Offers.Where(o => o.ServiceCategoryId == offer.ServiceCategoryId && o.State == "Approved"))
                        old.State = "Superseded";
                offer.State = decision;
                offer.Reason = reason;
            }
        }
        if (decision == "Approved" && pending.Count > 0) p.ListPrice(p.Offers.Where(o => o.State == "Approved").Select(o => o.Terms).ToList());
        if (p.ApprovalStatus != "Approved" || decision == "Suspended")
        {
            p.ApprovalStatus = decision;
            p.IsActive = decision == "Approved";
        }
        p.ReviewReason = reason;
        db.ProviderDecisions.Add(new ProviderDecision { ProviderId = id, AdminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Decision = decision, Reason = reason ?? "" });
        if (decision is "Approved" or "Rejected" or "Changes Requested")
        {
            var (title, body) = decision switch
            {
                "Approved" => ("تمت الموافقة على طلبك", previous == "Approved"
                    ? "تمت الموافقة على تعديلات شروط خدمتك. سجّل الدخول لمراجعة الشروط المعتمدة."
                    : "تمت الموافقة على طلبك كمقدّم خدمة. سجّل الدخول إلى حسابك لإكمال إعداد اشتراكك والبدء باستقبال الطلبات."),
                "Rejected" => (previous == "Approved" ? "رُفض تعديل شروط الخدمة" : "رُفض طلب تسجيل مقدّم الخدمة",
                    $"سبب الرفض: {reason!.Trim()}\nسجّل الدخول لتعديل بيانات الطلب وإعادة إرساله للمراجعة."),
                _ => ("طلب تعديل البيانات", $"التعديلات المطلوبة: {reason!.Trim()}\nسجّل الدخول لتعديل طلبك وإعادة إرساله للمراجعة.")
            };
            db.Notifications.Add(new Notification
            {
                UserId = p.UserId, Kind = Notification.ReviewEmail, Title = title, Body = body,
                Link = "/Client/Account/Login", EmailDue = DateTime.UtcNow
            });
        }
        else
            WorkflowNotices.Add(db, p.UserId, $"Provider review · {decision}", reason ?? "Your review is complete.", "/Provider/Terms/Index");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
