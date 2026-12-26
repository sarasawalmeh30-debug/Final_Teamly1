using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

public class WorkflowNotices(TeamlyDbContext db, TeamlyEmailSender mail)
{
    public static void Add(TeamlyDbContext db, string user, string title, string body, string link) =>
        db.Notifications.Add(new Notification { UserId = user, Title = title, Body = body.Length>1000?body[..1000]:body,
            Kind = "workflow", Link = link, EmailDue = DateTime.UtcNow });

    public const string Important = "agreement_issue";

    public static async Task ReportIssue(TeamlyDbContext db, Booking booking, Agreement agreement)
    {
        var request = booking.Request;
        var body = $"{request.Project.Name} · #{booking.Id}\n{request.Project.Client.DisplayName} → {request.Provider.DisplayBusinessName}\n{agreement.Objection}";
        var recipients = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
            where role.Name == "Admin" select ur.UserId).ToListAsync();
        foreach (var user in recipients)
            db.Notifications.Add(new Notification {
                UserId = user, Kind = Important, Title = $"Client reported a problem · {agreement.Kind}",
                Body = body.Length > 1000 ? body[..997] + "..." : body,
                Link = $"/Bookings/Details/{booking.Id}?agreement={agreement.Id}"
            });
    }

    public static async Task Admins(TeamlyDbContext db, string title, string body, string link)
    {
        var ids = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
            where role.Name == "Admin" select ur.UserId).ToListAsync();
        foreach (var id in ids) Add(db, id, title, body, link);
    }

    public static void Both(TeamlyDbContext db, Booking b, string title)
    {
        var r = b.Request;
        var body = $"{r.Project.Name} · {b.Terms.Service} · #{b.Id}";
        var details = $"/Bookings/Details/{b.Id}";
        var destination = b.Stage switch {
            "Deposit due" or "Balance due" or "Compensation due" or ClaimDeadlines.Unpaid => $"/Client/Payment/Index?projectId={r.ProjectId}#payment-{b.Id}",
            "Preparing" or "On the way" or "On site" or "In use" or "Pickup requested" or "Pickup scheduled" or "Collecting" or "Inspecting"
                => $"/Client/DeliveryTracking/Index?projectId={r.ProjectId}#delivery-{b.Id}",
            _ => details
        };
        Add(db,r.Project.ClientUserId,title,body,destination);
        Add(db,r.Provider.UserId,title,body,details);
    }

    public async Task Process(CancellationToken ct)
    {
        await ClaimDeadlines.Process(db, ct);
        var now = DateTime.UtcNow;
        var due = await db.Bookings.Include(b => b.Request.Project).Include(b => b.Request.Provider)
            .Where(b => b.Stage == "In use" && !b.EndNotified && b.Ends <= now.AddHours(1)
                && (!b.Reminded || b.Ends <= now)).ToListAsync(ct);
        foreach (var b in due)
        {
            var ended = b.Ends <= now;
            var updated = await db.Bookings.Where(x => x.Id == b.Id && x.Stage == "In use" && !x.EndNotified &&
                (ended || !x.Reminded)).ExecuteUpdateAsync(u => u.SetProperty(x => x.Reminded, true)
                    .SetProperty(x => x.EndNotified, ended), ct);
            if (updated == 1) Both(db, b, ended ? "Rental ended · request pickup" : "Rental ends within an hour");
        }
        await db.SaveChangesAsync(ct);
        var outbox = db.Notifications.IgnoreQueryFilters(["InboxOnly"]);
        var queue = await outbox.AsNoTracking().Include(n => n.User)
            .Where(n => n.EmailDue <= now && n.EmailAttempts < 5).OrderBy(n => n.EmailDue).Take(12).ToListAsync(ct);
        foreach (var notice in queue)
        {
            var claimed = await outbox.Where(n => n.Id == notice.Id && n.EmailDue <= now)
                .ExecuteUpdateAsync(u => u.SetProperty(n => n.EmailDue, now.AddMinutes(10))
                    .SetProperty(n => n.EmailAttempts, n => n.EmailAttempts + 1), ct);
            if (claimed == 1 && await mail.SendUpdate(notice, ct))
                await outbox.Where(n => n.Id == notice.Id).ExecuteUpdateAsync(u => u.SetProperty(n => n.EmailDue, (DateTime?)null), ct);
        }
    }
}