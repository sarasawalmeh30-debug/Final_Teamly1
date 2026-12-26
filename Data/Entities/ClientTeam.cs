using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

/// <summary>
/// A provider and time that a client picked but did not request yet.
/// <see cref="OwnerKey"/> is the account id, or "guest:" and a random number from the visitor's cookie.
/// </summary>
[Index(nameof(OwnerKey))]
public class TeamSelection
{
    public int Id { get; set; }
    [MaxLength(450)] public string OwnerKey { get; set; } = "";
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public int? OfferId { get; set; }
    public ServiceOffer? Offer { get; set; }
    /// <summary>Set when this provider replaces another one on an existing project.</summary>
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public DateTime ScheduledFor { get; set; }
    public int DurationHours { get; set; } = 1;
    /// <summary>What the client needs in the provider's own unit, such as 3 hours or 50 photos.</summary>
    public int Quantity { get; set; } = 1;
    /// <summary>How many times the listed price is charged for that quantity.</summary>
    public int PackageCount { get; set; } = 1;
    [MaxLength(300)] public string? DeliveryLocation { get; set; }
    [MaxLength(1500)] public string? DeliveryNotes { get; set; }
    /// <summary>Answers to the provider's options, as a list of <see cref="ClientChoice"/>.</summary>
    public string? Choices { get; set; }
    public List<RequestPhoto> Photos { get; set; } = [];
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>The project name and destination a client left on the Find Your Team page.</summary>
[Index(nameof(OwnerKey), IsUnique = true)]
public class TeamDraft
{
    public int Id { get; set; }
    [MaxLength(450)] public string OwnerKey { get; set; } = "";
    [MaxLength(180)] public string ProjectName { get; set; } = "";
    /// <summary>The open project that receives the requests. Empty means a new project.</summary>
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
