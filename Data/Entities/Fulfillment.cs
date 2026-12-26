using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

public enum FulfillmentType { ServiceOnly, DeliveryOnly, DeliveryAndReturn }

public record DamageRule(string Item, string Damage, string Description, decimal Fee, int Quantity);
/// <summary>One thing a client can choose or answer before sending a request.</summary>
/// <param name="Price">Added to the total. A number charges it for each piece.</param>
public record ServiceOption(string Label, string Kind, decimal Price = 0, OptionChoice[]? Choices = null)
{
    public const string Number = "number", Choice = "choice", Extra = "extra", Text = "text", Photos = "photos";

    private static bool Money(decimal value) => value is >= 0 and <= 1000000 && decimal.Round(value, 2) == value;
    private static bool Name(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 80;
    public bool Valid() => Name(Label) && Money(Price) && Kind switch
    {
        Number or Extra => Choices is null or [],
        Text or Photos => Price == 0 && Choices is null or [],
        Choice => Price == 0 && Choices is { Length: >= 2 and <= 12 } && Choices.All(x => x is not null && Name(x.Label) && Money(x.Price))
            && Choices.Select(x => x.Label.Trim().ToUpperInvariant()).Distinct().Count() == Choices.Length,
        _ => false
    };
}
public record OptionChoice(string Label, decimal Price = 0);
/// <summary>A client's answer, with the price it had when the client chose it.</summary>
public record ClientChoice(string Label, string Kind, string Value, decimal Price);

public record Terms(string Service, decimal Price, decimal Deposit, bool Fixed, string Description,
    string Cancellation, string Refund, string Delivery, string Returns, string Care, string Late,
    string Notes, DamageRule[] Rules, FulfillmentType? Override = null, ServiceOption[]? Options = null, decimal Extras = 0, bool PerItem = false, string? Unit = null, int? Capacity = null)
{
    public const decimal CommissionRate = 0.15m;
    // PerItem: the client pays for the chairs, photos or extras they choose, so there is no package. Price is then an optional base fee.
    public bool HasItemPrice => Options?.Any(o => o.Price > 0 || o.Choices?.Any(c => c.Price > 0) == true) == true;
    /// <summary>The lowest amount a client can pay for one item, or the base fee when there is one.</summary>
    public decimal From => !PerItem || Price > 0 ? Price
        : (Options ?? []).SelectMany(o => (o.Choices ?? []).Select(c => c.Price).Append(o.Price)).Where(p => p > 0).DefaultIfEmpty(0).Min();
    /// <summary>The service price and the options one client chose. Extras are only set on a booking's copy.</summary>
    public decimal Total(int packages) => Price * packages + Extras;
    public decimal Commission(int packages) => decimal.Round(Total(packages) * CommissionRate, 2, MidpointRounding.AwayFromZero);
    public decimal Due(int packages = 1) => Fixed ? Math.Min(Deposit, Total(packages)) : decimal.Round(Total(packages) * Deposit / 100m, 2, MidpointRounding.AwayFromZero);
    public bool Valid() => Price is >= 0 and <= 100000000 && (PerItem ? HasItemPrice : Price > 0) && Price == decimal.Round(Price, 2)
        && Deposit > 0 && Deposit == decimal.Round(Deposit, 2) && Deposit <= (!Fixed ? 100 : PerItem ? 100000000 : Price) && (PerItem || Due() > 0)
        && !string.IsNullOrWhiteSpace(Description) && !string.IsNullOrWhiteSpace(Cancellation)
        && !string.IsNullOrWhiteSpace(Refund) && Override.HasValue && Enum.IsDefined(Override.Value)
        && Rules is { Length: <= 100 } && Rules.All(r => r != null && !string.IsNullOrWhiteSpace(r.Item)
            && !string.IsNullOrWhiteSpace(r.Damage) && r.Quantity is > 0 and <= 10000
            && r.Fee is > 0 and <= 1000000 && decimal.Round(r.Fee, 2) == r.Fee)
        && Rules.Select(r => (r.Item.Trim().ToUpperInvariant(), r.Damage.Trim().ToUpperInvariant())).Distinct().Count() == Rules.Length
        && (Capacity is >= 1 and <= 100000 || Capacity is null && Service != "Venues & Halls")
        && Extras == 0 && (Unit is null or "package" or "hour") && (Options is null || Options.Length <= 40 && Options.All(o => o is not null && o.Valid())
            && Options.Count(o => o.Kind == ServiceOption.Photos) <= 1
            && Options.Select(o => o.Label.Trim().ToUpperInvariant()).Distinct().Count() == Options.Length)
        && JsonSerializer.Serialize(this).Length <= 30000;
}

public class ServiceOffer
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public int ServiceCategoryId { get; set; }
    public ServiceCategory ServiceCategory { get; set; } = null!;
    public string Content { get; set; } = "";
    [NotMapped] public Terms Terms => JsonSerializer.Deserialize<Terms>(Content)!;
    [MaxLength(30)] public string State { get; set; } = "Pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
}

public class ProviderDecision
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public string AdminId { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Decision { get; set; } = "";
    public string Reason { get; set; } = "";
}

public class Booking
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public ProjectRequest Request { get; set; } = null!;
    public int OfferId { get; set; }
    public ServiceOffer Offer { get; set; } = null!;
    public string Snapshot { get; set; } = "";
    [NotMapped] public Terms Terms => JsonSerializer.Deserialize<Terms>(Snapshot)!;
    public FulfillmentType Mode { get; set; }
    public string Location { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>What the client chose from the provider's options, as a list of <see cref="ClientChoice"/>.</summary>
    public string? Choices { get; set; }
    public DateTime Starts { get; set; }
    public DateTime Ends { get; set; }
    [MaxLength(48)] public string Stage { get; set; } = "Booking agreement";
    [ConcurrencyCheck] public int Version { get; set; }
    public bool DepositPaid { get; set; }
    public bool Reminded { get; set; }
    public bool EndNotified { get; set; }
    [Precision(18,2)] public decimal Received { get; set; }
    [Precision(18,2)] public decimal Claim { get; set; }
    public bool ClaimPaid { get; set; }
    /// <summary>Last time to answer or pay the current claim. Empty when no one has to act by a date.</summary>
    public DateTime? ClaimDue { get; set; }
    /// <summary>0 = nothing sent, 1 = reminder sent, 2 = overdue notice sent.</summary>
    public int ClaimNotice { get; set; }
    public string? Inspection { get; set; }
    public string? Inventory { get; set; }
    public DateTime? PickupAt { get; set; }
    public List<Agreement> Agreements { get; set; } = [];
    public List<BookingEvent> Events { get; set; } = [];
    public List<PaymentRecord> Payments { get; set; } = [];
    [NotMapped] public decimal Total => Terms.Total(Request.PackageCount);
    [NotMapped] public decimal Deposit => Terms.Due(Request.PackageCount);
    [NotMapped] public decimal Balance => Total - Received;
}

/// <summary>A picture of the style a client wants. It belongs to a picked provider first, then to the sent booking.</summary>
public class RequestPhoto
{
    public int Id { get; set; }
    public int? TeamSelectionId { get; set; }
    public TeamSelection? TeamSelection { get; set; }
    public int? BookingId { get; set; }
    public Booking? Booking { get; set; }
    public byte[] Image { get; set; } = [];
}

public record Piece(string Item, int Quantity);
public record Finding(string Item, int Returned, int Damaged, int? DamageRule, int? MissingRule, string Note);
public class Agreement
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int Version { get; set; }
    public string Kind { get; set; } = "";
    public string Details { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public byte[] ProviderSignature { get; set; } = [];
    public DateTime SignedAt { get; set; } = DateTime.UtcNow;
    public string? ClientId { get; set; }
    public byte[]? ClientSignature { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? Objection { get; set; }
    [Precision(18,2)] public decimal Cash { get; set; }
}

public class BookingEvent
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int Version { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string ActorId { get; set; } = "";
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Note { get; set; } = "";
    public List<BookingProof> Proofs { get; set; } = [];
}

/// <summary>How an admin is handling one agreement that a client objected to.</summary>
public class IssueReport
{
    public int Id { get; set; }
    public int AgreementId { get; set; }
    public Agreement Agreement { get; set; } = null!;
    [MaxLength(20)] public string Status { get; set; } = "In review";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public List<IssueMessage> Messages { get; set; } = [];
}

/// <summary>A message between TEAMLY and one or both parties of a reported agreement.</summary>
public class IssueMessage
{
    public int Id { get; set; }
    public int IssueReportId { get; set; }
    public IssueReport IssueReport { get; set; } = null!;
    [MaxLength(450)] public string SenderUserId { get; set; } = "";
    /// <summary>Admin, Client or Provider.</summary>
    [MaxLength(20)] public string Sender { get; set; } = "";
    /// <summary>Client, Provider, Both or Admin.</summary>
    [MaxLength(20)] public string Audience { get; set; } = "";
    [MaxLength(1000)] public string Body { get; set; } = "";
    public bool Resolution { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

public class BookingProof
{
    public int Id { get; set; }
    public int BookingEventId { get; set; }
    public BookingEvent BookingEvent { get; set; } = null!;
    public byte[] Image { get; set; } = [];
}