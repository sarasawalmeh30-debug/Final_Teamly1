using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>What each provider membership costs and unlocks. Change plan rules here.</summary>
public static class ProviderPlans
{
    public const string Free = "Free", Professional = "Professional", Business = "Business";
    public const int RenewalDays = 7;

    public static decimal Price(string plan, bool company) => plan switch
    {
        Professional => company ? 14.17m : 7.08m,
        Business => company ? 21.26m : 10.63m,
        _ => 0m
    };

    /// <summary>Requests a provider can accept each calendar month. Null means unlimited.</summary>
    public static int? MonthlyRequests(int tier) => tier switch { 2 => null, 1 => 10, _ => 1 };

    public static string Name(int tier) => tier switch { 2 => Business, 1 => Professional, _ => Free };

    /// <summary>Providers with a paid plan in force: 2 for Business, 1 for Professional. Others are on Free.</summary>
    public static async Task<Dictionary<int, int>> Tiers(TeamlyDbContext db, int? providerId = null, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var rows = await db.Subscriptions.AsNoTracking()
            .Where(s => s.Status == "Active" && (s.PlanName == Business || s.PlanName == Professional)
                && (s.RenewsAt == null || s.RenewsAt > now) && (providerId == null || s.ProviderProfileId == providerId))
            .Select(s => new { s.ProviderProfileId, s.PlanName }).ToListAsync(ct);
        return rows.GroupBy(r => r.ProviderProfileId)
            .ToDictionary(g => g.Key, g => g.Max(r => r.PlanName == Business ? 2 : 1));
    }

    public static async Task<int> Tier(TeamlyDbContext db, int providerId, CancellationToken ct = default) =>
        (await Tiers(db, providerId, ct)).GetValueOrDefault(providerId);

    /// <summary>First moment of the current month in Amman (UTC+3), as UTC.</summary>
    public static DateTime MonthStart()
    {
        var local = DateTime.UtcNow.AddHours(3);
        return new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-3);
    }

    public static Task<int> AcceptedThisMonth(TeamlyDbContext db, int providerId, CancellationToken ct = default)
    {
        var start = MonthStart();
        return db.ProjectRequests.CountAsync(r => r.ProviderProfileId == providerId
            && r.Status == RequestStatus.Accepted && r.RespondedAt >= start, ct);
    }

    /// <summary>Returns ended paid plans to Free and reminds providers three days before a plan ends.</summary>
    public static async Task ProcessRenewals(TeamlyDbContext db, CancellationToken ct)
    {
        const string page = "/Provider/Subscription/Index";
        var now = DateTime.UtcNow;
        var soon = now.AddDays(3);
        var due = await db.Subscriptions.AsNoTracking()
            .Where(s => s.Status == "Active" && s.Price > 0 && s.RenewsAt != null && s.RenewsAt <= soon)
            .Select(s => new { s.Id, s.ProviderProfileId, s.PlanName, s.RenewsAt, s.Provider.UserId }).ToListAsync(ct);
        foreach (var plan in due)
        {
            if (plan.RenewsAt > now)
            {
                var link = $"{page}?renew={plan.Id}";
                if (!await db.Notifications.AnyAsync(n => n.UserId == plan.UserId && n.Link == link, ct))
                    WorkflowNotices.Add(db, plan.UserId, "Your plan ends soon",
                        $"Your {plan.PlanName} plan ends on {plan.RenewsAt.Value.AddHours(3):dd MMM yyyy}. Renew it to keep its features.", link);
                await db.SaveChangesAsync(ct);
                continue;
            }
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var ended = await db.Subscriptions.Where(s => s.Id == plan.Id && s.Status == "Active")
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, "Expired"), ct);
            if (ended == 1)
            {
                if (!await db.Subscriptions.AnyAsync(s => s.ProviderProfileId == plan.ProviderProfileId && s.Status == "Active", ct))
                    db.Subscriptions.Add(new ProviderSubscription { ProviderProfileId = plan.ProviderProfileId,
                        PlanName = Free, Price = 0m, Currency = "JOD", Status = "Active" });
                WorkflowNotices.Add(db, plan.UserId, "Your plan ended",
                    $"Your {plan.PlanName} plan ended and your account is now on Free.", page);
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
    }
}
