using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Reads a client's requests for the tracking page. Every query is limited to that client.</summary>
public sealed class ClientTracking(TeamlyDbContext db, ClientTeam team)
{
    public async Task<TrackingViewModel> Load(string clientId, int? projectId, int? requestId)
    {
        var projects = (await db.Projects.AsNoTracking().Where(p => p.ClientUserId == clientId && p.Requests.Any())
            .OrderByDescending(p => p.Id).Select(p => new
            {
                p.Id, p.Name, Requests = p.Requests.OrderByDescending(r => r.Id).Select(r => new
                {
                    r.Id, r.Provider.DisplayBusinessName, r.Status,
                    Service = r.Booking == null ? r.Provider.ServiceCategory : r.Booking.Offer.ServiceCategory.Name
                }).ToList()
            }).ToListAsync())
            .Select(p => new TrackedProject(p.Id, p.Name, p.Requests.Select(r => new TrackedRequest(r.Id, r.DisplayBusinessName, r.Service, r.Status)).ToList())).ToList();

        // Open on a request that is still going on. A refused one opens only when nothing else is left.
        if (projectId is null && requestId is null)
        {
            var open = projects.SelectMany(p => p.Requests.Select(r => (Project: p.Id, Request: r)))
                .Where(x => x.Request.Status is RequestStatus.Pending or RequestStatus.Accepted)
                .OrderBy(x => x.Request.Status == RequestStatus.Pending ? 0 : 1).ThenByDescending(x => x.Request.Id).FirstOrDefault();
            if (open.Request is not null) (projectId, requestId) = (open.Project, open.Request.Id);
        }
        projectId ??= projects.FirstOrDefault()?.Id
            ?? await db.Projects.Where(p => p.ClientUserId == clientId).OrderByDescending(p => p.CreatedAt).Select(p => (int?)p.Id).FirstOrDefaultAsync();
        if (projectId is null) return new() { Message = "Create a project and send a provider request to view tracking." };
        var project = await db.Projects.AsNoTracking().Where(p => p.Id == projectId && p.ClientUserId == clientId).Select(p => new
        {
            p.Id, p.Name, p.Location, p.ServiceCategory, p.EventDate, ConversationId = p.Conversations.Select(c => (int?)c.Id).FirstOrDefault(),
            Requests = p.Requests.OrderBy(r => r.CreatedAt).Select(r => new
            {
                r.Id, r.ProviderProfileId, r.Provider.DisplayBusinessName, r.Status, r.ScheduledFor, r.ResponseDueAt, r.PackageCount, r.ScheduledDurationHours,
                r.Provider.StartingPrice, r.Provider.PricingUnit, r.Provider.PricingQuantity,
                Service = r.Booking == null ? r.Provider.ServiceCategory : r.Booking.Offer.ServiceCategory.Name,
                Snapshot = r.Booking == null ? null : r.Booking.Snapshot,
                Rating = r.Provider.Reviews.Select(x => (double?)x.Rating).Average(),
                Reason = r.History.Where(h => h.NewStatus == RequestStatus.Rejected).OrderByDescending(h => h.ChangedAt).Select(h => h.Note).FirstOrDefault()
            }).ToList()
        }).SingleOrDefaultAsync();
        if (project is null) return new() { Projects = projects, Message = "Project was not found." };

        var current = requestId is null ? project.Requests.MaxBy(r => r.Id) : project.Requests.FirstOrDefault(r => r.Id == requestId) ?? project.Requests.FirstOrDefault();
        var declined = current?.Status is RequestStatus.Rejected or RequestStatus.Expired;
        var alternatives = declined ? await Alternatives(clientId, project.Id, current!.Id) : [];
        var picked = declined ? (await team.Selections(project.Id)).FirstOrDefault() : null;
        if (picked is not null && alternatives.All(a => a.Id != picked.ProviderProfileId || a.OfferId != picked.OfferId)) picked = null;
        return new()
        {
            Projects = projects, ProjectId = project.Id, Name = project.Name, Location = project.Location, Service = project.ServiceCategory,
            EventDate = project.EventDate, Team = project.Requests.Count, ConversationId = project.ConversationId, Alternatives = alternatives, Picked = picked,
            Provider = current is null ? null : new(current.Id, current.ProviderProfileId, current.DisplayBusinessName, current.Service, current.Rating, current.Status,
                // Use the agreed price when available. Older requests only have the listed rate.
                current.Snapshot is not null ? System.Text.Json.JsonSerializer.Deserialize<Terms>(current.Snapshot)!.Total(current.PackageCount)
                    : current.PricingUnit == "hour" ? current.StartingPrice * current.ScheduledDurationHours / Math.Max(1, current.PricingQuantity)
                    : current.StartingPrice * current.PackageCount,
                current.ScheduledFor, current.ResponseDueAt,
                // Requests rejected before reasons were required only hold this default note.
                current.Status == RequestStatus.Rejected && current.Reason != "Provider rejected the request." ? current.Reason : null)
        };
    }

    /// <summary>Providers of the same service who have no request on this project yet.</summary>
    private async Task<List<Alternative>> Alternatives(string clientId, int projectId, int requestId)
    {
        var request = await db.ProjectRequests.AsNoTracking().Where(r => r.Id == requestId && r.ProjectId == projectId && r.Project.ClientUserId == clientId)
            .Select(r => new
            {
                r.Project.Location, r.Message, Booked = r.Booking == null ? null : r.Booking.Offer.ServiceCategory.Name,
                ProviderServices = r.Provider.ServiceCategory, ProjectServices = r.Project.ServiceCategory
            }).SingleAsync();
        var comparer = StringComparer.OrdinalIgnoreCase;
        static string[] Services(string? names) => (names ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        // A booked offer is authoritative. Older requests stored the service in the generated message.
        var requested = Services(request.Booked);
        if (requested.Length == 0)
        {
            const string prefix = "Please contact me about ";
            var message = request.Message ?? "";
            var end = message.IndexOf(" on ", StringComparison.Ordinal);
            if (message.StartsWith(prefix, StringComparison.Ordinal) && end > prefix.Length) requested = Services(message[prefix.Length..end]);
            else
            {
                var offered = Services(request.ProviderServices);
                requested = offered.Length == 1 ? offered : offered.Intersect(Services(request.ProjectServices), comparer).ToArray();
            }
        }
        if (requested.Length == 0) return [];

        var alreadyRequested = db.ProjectRequests.Where(r => r.ProjectId == projectId).Select(r => r.ProviderProfileId);
        var candidates = await db.ProviderProfiles.AsNoTracking()
            .Where(p => p.IsActive && p.ApprovalStatus == "Approved" && !alreadyRequested.Contains(p.Id))
            .Select(p => new
            {
                p.Id, p.DisplayBusinessName, p.ServiceCategory, p.Location, HasOffers = p.Offers.Any(),
                Offers = p.Offers.Where(o => o.State == "Approved" && o.ServiceCategory.IsActive).OrderByDescending(o => o.Id).Select(o => new { o.Id, o.ServiceCategory.Name }).ToList(),
                Rating = p.Reviews.Select(r => (double?)r.Rating).Average()
            }).ToListAsync();
        var tiers = await ProviderPlans.Tiers(db);
        return candidates.Select(p =>
        {
            var offer = p.Offers.FirstOrDefault(o => requested.Contains(o.Name, comparer));
            var service = p.HasOffers ? offer?.Name : Services(p.ServiceCategory).FirstOrDefault(s => requested.Contains(s, comparer));
            return new Alternative(p.Id, p.DisplayBusinessName, service ?? "", offer?.Id, p.Location, p.Rating, tiers.GetValueOrDefault(p.Id));
        }).Where(p => p.Service.Length > 0)
          .OrderByDescending(p => p.Location.Contains(request.Location, StringComparison.OrdinalIgnoreCase))
          .ThenByDescending(p => p.PlanTier).ThenByDescending(p => p.Rating ?? 0).ThenBy(p => p.Id).Take(9).ToList();
    }
}
