namespace TEAMLY.Web.Areas.Admin.Models;

// One row per database record, shared by the admin pages.
public record ClientRow(string Id, string Name, string? Email, string? Phone, string Type, string Status, DateTime Created, string? Location);
public record ProviderRow(int Id, string Name, string? Email, string? Phone, string Type, string Status, DateTime Created,
    string[] Services, string Location, decimal? StartingPrice);
public record ProjectRow(int Id, string Name, string ClientId, string Client, string? ClientEmail, int[] ProviderIds, string Provider,
    string[] Services, decimal Budget, string Status, DateTime Created);
public record RequestRow(int Id, int ProjectId, string Project, string Client, int ProviderId, string Provider, string Service, string Status, DateTime Created)
{
    /// <summary>When the request was accepted, rejected or expired.</summary>
    public DateTime? Answered { get; init; }
}
public record PaymentRow(int Id, string Payer, string Project, int ProjectId, string PaymentType, int? BookingId, decimal? BalanceAfter,
    string? Reference, string? Provider, decimal Amount, decimal Commission, string Method, string Status, bool Sandbox, DateTime Created);
public record SubscriptionRow(int Id, int ProviderId, string Provider, string Type, string Plan, decimal Price, string Currency,
    string Status, DateTime Created, DateTime? Renewal);
public record MeetingRow(int Id, string Project, int ProjectId, string StartedBy, DateTime Started, DateTime? Ended, List<string> Members)
{
    /// <summary>A meeting whose end never arrived, for example after a lost connection, stops counting as open after four hours.</summary>
    public string Length => Ended is { } end ? $"{Math.Max(1, (int)Math.Round((end - Started).TotalMinutes))} min"
        : DateTime.UtcNow - Started < TimeSpan.FromHours(4) ? "In progress" : "Not recorded";
}
public record ActivityRow(DateTime At, string Event, string Detail);
