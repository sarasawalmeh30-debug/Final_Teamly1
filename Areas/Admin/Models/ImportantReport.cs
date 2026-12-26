using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Admin.Models;

/// <summary>One client report in the Important inbox, with the shared follow-up of all admins.</summary>
public record ImportantReport(Notification Notice, int AgreementId, IssueReport? Report)
{
    public string Status => Report?.Status ?? (Notice.ReadAt == null ? "New" : "In review");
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
