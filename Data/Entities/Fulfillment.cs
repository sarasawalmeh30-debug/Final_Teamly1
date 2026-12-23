using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

public enum FulfillmentType { ServiceOnly, DeliveryOnly, DeliveryAndReturn }

public record DamageRule(string Item, string Damage, string Description, decimal Fee, int Quantity);
public record Terms(string Service, decimal Price, decimal Deposit, bool Fixed, string Description,
    string Cancellation, string Refund, string Delivery, string Returns, string Care, string Late,
    string Notes, DamageRule[] Rules, FulfillmentType? Override = null)
{
    public const decimal CommissionRate = 0.15m;
    public decimal Commission(int packages) => decimal.Round(Price * packages * CommissionRate, 2, MidpointRounding.AwayFromZero);
    public decimal Due(int packages = 1) => Fixed ? Deposit : decimal.Round(Price * packages * Deposit / 100m, 2, MidpointRounding.AwayFromZero);
    public bool Valid() => Price is > 0 and <= 100000000 && Price == decimal.Round(Price, 2)
        && Deposit > 0 && Deposit == decimal.Round(Deposit, 2) && Deposit <= (Fixed ? Price : 100) && Due() > 0
        && !string.IsNullOrWhiteSpace(Description) && !string.IsNullOrWhiteSpace(Cancellation)
        && !string.IsNullOrWhiteSpace(Refund) && Override.HasValue && Enum.IsDefined(Override.Value)
        && Rules is { Length: <= 100 } && Rules.All(r => r != null && !string.IsNullOrWhiteSpace(r.Item)
            && !string.IsNullOrWhiteSpace(r.Damage) && r.Quantity is > 0 and <= 10000
            && r.Fee is > 0 and <= 1000000 && decimal.Round(r.Fee, 2) == r.Fee)
        && Rules.Select(r => (r.Item.Trim().ToUpperInvariant(), r.Damage.Trim().ToUpperInvariant())).Distinct().Count() == Rules.Length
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
    public string? Inspection { get; set; }
    public string? Inventory { get; set; }
    public DateTime? PickupAt { get; set; }
    public List<Agreement> Agreements { get; set; } = [];
    public List<BookingEvent> Events { get; set; } = [];
    public List<PaymentRecord> Payments { get; set; } = [];
    [NotMapped] public decimal Total => Terms.Price * Request.PackageCount;
    [NotMapped] public decimal Deposit => Terms.Due(Request.PackageCount);
    [NotMapped] public decimal Balance => Total - Received;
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

public class BookingProof
{
    public int Id { get; set; }
    public int BookingEventId { get; set; }
    public BookingEvent BookingEvent { get; set; } = null!;
    public byte[] Image { get; set; } = [];
}