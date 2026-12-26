using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Models;

/// <summary>A request in the provider picker.</summary>
public sealed record TrackedRequest(int Id, string Provider, string Service, RequestStatus Status);
public sealed record TrackedProject(int Id, string Name, List<TrackedRequest> Requests);

/// <summary>The request that the page is showing.</summary>
public sealed record TrackedProvider(int Id, int ProviderId, string Name, string Service, double? Rating, RequestStatus Status,
    decimal? Budget, DateTime? ScheduledFor, DateTime? ResponseDueAt, string? RejectionReason);

/// <summary>Another provider for a declined or expired request.</summary>
public sealed record Alternative(int Id, string Name, string Service, int? OfferId, string Location, double? Rating, int PlanTier);

public sealed record TrackingViewModel
{
    public List<TrackedProject> Projects { get; init; } = [];
    public int? ProjectId { get; init; }
    public string Name { get; init; } = "Project unavailable";
    public string Location { get; init; } = "";
    public string Service { get; init; } = "";
    public DateTime? EventDate { get; init; }
    public int Team { get; init; }
    public int? ConversationId { get; init; }
    public TrackedProvider? Provider { get; init; }
    public List<Alternative> Alternatives { get; init; } = [];
    /// <summary>The replacement and time the client already picked on the provider's profile.</summary>
    public TeamSelection? Picked { get; init; }
    public string? Message { get; init; }

    public bool Declined => Provider?.Status is RequestStatus.Rejected or RequestStatus.Expired;
    public static string Badge(RequestStatus? status) => status switch { RequestStatus.Accepted => "accepted", RequestStatus.Pending => "pending", null => "", _ => "rejected" };

    /// <summary>The project badge and the two moving steps of the process line.</summary>
    public (string Project, string Waiting, string Confirmed) Steps => Provider?.Status switch
    {
        RequestStatus.Pending => ("In Progress", "Awaiting reply", "Not confirmed"),
        RequestStatus.Rejected => ("Request Rejected", "Request rejected", "Not confirmed"),
        RequestStatus.Expired => ("Request Expired", "Response window expired", "Not confirmed"),
        RequestStatus.Withdrawn => ("Cancelled", "Request withdrawn", "Not confirmed"),
        RequestStatus.Accepted => ("Confirmed", "Response received", "Provider accepted"),
        _ => ("No Provider", "No request", "Not confirmed")
    };

    public string TimeLeft
    {
        get
        {
            // The page keeps this line for answered requests too.
            if (Provider is null) return "--";
            if (Provider.Status != RequestStatus.Pending)
                return Provider.Status switch { RequestStatus.Accepted => "Accepted", RequestStatus.Withdrawn => "Request withdrawn", _ => "Request rejected" };
            var left = (Provider.ResponseDueAt ?? DateTime.UtcNow) - DateTime.UtcNow;
            return left <= TimeSpan.Zero ? "Time expired" : $"{(int)left.TotalHours}h {left.Minutes}m";
        }
    }
}
