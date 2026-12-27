using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Time limits for answering and paying a compensation claim, and what happens after they pass.</summary>
public static class ClaimDeadlines
{
    /// <summary>Stage of a claim that an admin closed without payment. The client can still pay it.</summary>
    public const string Unpaid = "Closed unpaid";
    public const int ReplyDays = 3, PayDays = 7;

    public static bool ClaimOverdue(this Booking b) => b.Stage == "Compensation due" && b.ClaimDue < DateTime.UtcNow;

    /// <summary>The client still has to answer a claim, by signing the return or by reporting a problem.</summary>
    public static bool AwaitingAnswer(this Booking b) => b.Stage == "Claim review"
        || b.Stage == "Awaiting client signature" && b.Claim > 0 && !b.ClaimPaid;

    public static void StartDeadline(this Booking b)
    {
        b.ClaimNotice = 0;
        b.ClaimDue = b.Stage switch
        {
            _ when b.AwaitingAnswer() || b.Stage == "Evidence requested" => DateTime.UtcNow.AddDays(ReplyDays),
            "Compensation due" => DateTime.UtcNow.AddDays(PayDays),
            _ => null
        };
    }

    /// <summary>Stops a new booking while the client has a compensation past its payment date.</summary>
    public static async Task CheckClient(TeamlyDbContext db, string clientId)
    {
        var now = DateTime.UtcNow;
        var claim = await db.Bookings.Where(b => b.Request.Project.ClientUserId == clientId
                && (b.Stage == Unpaid || b.Stage == "Compensation due" && b.ClaimDue < now))
            .Select(b => new { b.Id, b.Claim }).FirstOrDefaultAsync();
        if (claim != null)
            throw new InvalidOperationException(FormattableString.Invariant(
                $"You have an overdue compensation of {claim.Claim:0.00} JOD for booking #{claim.Id}. Pay it from the Payments page before making a new booking."));
    }

    public static async Task Process(TeamlyDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var open = await db.Bookings.Include(b => b.Request.Project).Include(b => b.Request.Provider)
            .Where(b => (b.Stage == "Claim review" || b.Stage == "Evidence requested" || b.Stage == "Compensation due"
                    || b.Stage == "Awaiting client signature" && b.Claim > 0 && !b.ClaimPaid)
                && b.ClaimNotice < 2 && (b.ClaimDue == null || b.ClaimDue <= now.AddDays(1))).ToListAsync(ct);
        foreach (var b in open)
        {
            // Claims opened before time limits existed get the full time from now.
            if (b.ClaimDue == null) b.StartDeadline();
            else if (b.ClaimDue > now)
            {
                if (b.ClaimNotice > 0) continue;
                b.ClaimNotice = 1;
                Remind(db, b);
            }
            else await Expire(db, b);
        }
        try { await db.SaveChangesAsync(ct); }
        // Someone acted on a booking at the same moment. The next run reads its new stage.
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
    }

    private static string About(Booking b) => FormattableString.Invariant($"{b.Request.Project.Name} · {b.Claim:0.00} JOD · #{b.Id}");
    private static string Details(Booking b) => $"/Bookings/Details/{b.Id}";
    private static string Payment(Booking b) => $"/Client/Payment/Index?projectId={b.Request.ProjectId}#payment-{b.Id}";

    private static void Remind(TeamlyDbContext db, Booking b)
    {
        var client = b.Request.Project.ClientUserId;
        if (b.Stage == "Compensation due") WorkflowNotices.Add(db, client, "Compensation payment is due within a day", About(b), Payment(b));
        else WorkflowNotices.Add(db, client, b.AwaitingAnswer() ? "Answer the compensation claim within a day" : "Send your evidence within a day", About(b), Details(b));
        if (b.Stage == "Evidence requested")
            WorkflowNotices.Add(db, b.Request.Provider.UserId, "Send your evidence within a day", About(b), Details(b));
    }

    private static async Task Expire(TeamlyDbContext db, Booking b)
    {
        var client = b.Request.Project.ClientUserId;
        var provider = b.Request.Provider.UserId;
        var unpaid = b.Stage == "Compensation due";
        b.Events.Add(new BookingEvent { Actor = "TEAMLY", Action = unpaid ? "Payment overdue" : "No reply in time", Version = ++b.Version });
        if (unpaid)
        {
            b.ClaimNotice = 2;
            WorkflowNotices.Add(db, client, "Compensation overdue · new bookings are paused", About(b), Payment(b));
            WorkflowNotices.Add(db, provider, "Compensation overdue · TEAMLY was notified", About(b), Details(b));
            await WorkflowNotices.Admins(db, "Compensation overdue · review the case", About(b), Details(b));
            return;
        }
        b.Stage = "Disputed";
        b.StartDeadline();
        WorkflowNotices.Add(db, client, "No reply in time · TEAMLY will decide the claim", About(b), Details(b));
        WorkflowNotices.Add(db, provider, "No reply in time · TEAMLY will decide the claim", About(b), Details(b));
        await WorkflowNotices.Admins(db, "No reply in time · decide the claim", About(b), Details(b));
    }
}
