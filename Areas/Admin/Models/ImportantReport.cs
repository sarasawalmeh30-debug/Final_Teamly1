using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Admin.Models;

/// <summary>One client report in the Important inbox, with the shared follow-up of all admins.</summary>
public record ImportantReport(Notification Notice, int AgreementId, IssueReport? Report, ReportParties? Parties)
{
    public string Status => Report?.Status ?? (Notice.ReadAt == null ? "New" : "In review");
}

/// <summary>Who the report is about, read from the accounts as they are now.</summary>
public record ReportParties(int AgreementId, string Client, string? ClientEmail, string Provider, string AccountName, string? Representative, string? ProviderEmail)
{
    /// <summary>The person behind the business name, when it was stored separately.</summary>
    public string? Person => !string.IsNullOrWhiteSpace(Representative) ? Representative : AccountName != Provider ? AccountName : null;
}

public class ReportMessageForm
{
    public int Id { get; set; }
    [Required, RegularExpression("Client|Provider|Both")] public string Audience { get; set; } = "";
    [Required, StringLength(1000)] public string Body { get; set; } = "";
}

public class ReportResolutionForm
{
    public int Id { get; set; }
    [Required, StringLength(1000)] public string Body { get; set; } = "";
}
