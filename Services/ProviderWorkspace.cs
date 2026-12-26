using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Reads what the provider pages show. Every query is limited to the signed-in provider.</summary>
public sealed class ProviderWorkspace(TeamlyDbContext db)
{
    public async Task<List<ProviderRequest>> Requests(string userId) => (await db.ProjectRequests.AsNoTracking()
        .Where(x => x.Provider.UserId == userId).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Select(x => new
        {
            x.Id, x.ProjectId, Project = x.Project.Name, Client = x.Project.Client.DisplayName, x.Project.Location, x.Project.EventDate, x.Project.Budget,
            x.Message, x.Status, x.CreatedAt, x.ResponseDueAt, x.ScheduledFor, x.ScheduledDurationHours, x.PackageCount, x.Provider.DisplayBusinessName,
            Service = x.Booking == null ? x.Provider.ServiceCategory : x.Booking.Offer.ServiceCategory.Name,
            Booking = x.Booking == null ? null : new { x.Booking.Id, x.Booking.Notes, x.Booking.Location, x.Booking.Choices, x.Booking.Snapshot, Photos = db.RequestPhotos.Where(p => p.BookingId == x.Booking.Id).OrderBy(p => p.Id).Select(p => p.Id).ToList() },
            Reason = x.Status == RequestStatus.Rejected
                ? x.History.Where(h => h.NewStatus == RequestStatus.Rejected).OrderByDescending(h => h.ChangedAt).Select(h => h.Note).FirstOrDefault() : null,
            Conversation = x.Project.Conversations.Select(c => (int?)c.Id).FirstOrDefault(),
            Company = x.Provider.ProviderType == "Company", Team = x.CompanyAssignments.Select(a => new { a.Employee.Name, a.Status }).ToList()
        }).ToListAsync()).Select(x => new ProviderRequest(x.Id, x.ProjectId, string.IsNullOrWhiteSpace(x.Project) ? "Untitled project" : x.Project, x.Client,
            string.IsNullOrWhiteSpace(x.Service) ? "Project request" : x.Service, x.DisplayBusinessName, x.Status, x.Message, x.Booking?.Notes, x.Location,
            x.Booking?.Location, x.Budget, x.EventDate, x.CreatedAt, x.ResponseDueAt, x.ScheduledFor, x.ScheduledDurationHours, x.PackageCount,
            x.Booking?.Id, x.Conversation, x.Reason, x.Team.Select(a => (a.Name, a.Status)).ToList(),
            !x.Company || x.Team.Count > 0 && x.Team.All(a => a.Status == "Approved")) { PerItem = x.Booking is not null && System.Text.Json.JsonSerializer.Deserialize<Terms>(x.Booking.Snapshot)!.PerItem, Choices = new(ServiceOptions.Parse(x.Booking?.Choices), x.Booking?.Photos ?? []) }).ToList();

    public async Task<PlanUsage> Plan(int providerId)
    {
        var tier = await ProviderPlans.Tier(db, providerId);
        var active = await db.Subscriptions.AsNoTracking().Where(x => x.ProviderProfileId == providerId && x.Status == "Active")
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        return new(ProviderPlans.Name(tier), active is not null, tier > 0 ? active?.RenewsAt : null,
            ProviderPlans.MonthlyRequests(tier), await ProviderPlans.AcceptedThisMonth(db, providerId));
    }

    /// <summary>Performance numbers. Only the Business plan includes them.</summary>
    public async Task<Insights?> Insights(int providerId)
    {
        if (await ProviderPlans.Tier(db, providerId) < 2) return null;
        var since = DateTime.UtcNow.AddDays(-30);
        var recent = await db.ProjectRequests.AsNoTracking().Where(r => r.ProviderProfileId == providerId && r.CreatedAt >= since)
            .Select(r => new { r.Status, r.CreatedAt, r.RespondedAt }).ToListAsync();
        var closed = recent.Count(r => r.Status is RequestStatus.Accepted or RequestStatus.Rejected or RequestStatus.Expired);
        var replies = recent.Where(r => r.RespondedAt != null).Select(r => (r.RespondedAt!.Value - r.CreatedAt).TotalHours).ToList();
        var clients = await db.ProjectRequests.AsNoTracking().Where(r => r.ProviderProfileId == providerId && r.Status == RequestStatus.Accepted)
            .Select(r => new { r.Project.ClientUserId, r.ProjectId }).Distinct().ToListAsync();
        return new(recent.Count, closed == 0 ? null : (int)Math.Round(100.0 * recent.Count(r => r.Status == RequestStatus.Accepted) / closed),
            replies.Count == 0 ? null : Math.Round(replies.Average(), 1), clients.GroupBy(c => c.ClientUserId).Count(g => g.Count() > 1),
            await db.Reviews.Where(r => r.ProviderProfileId == providerId).Select(r => (double?)r.Rating).AverageAsync());
    }
}
