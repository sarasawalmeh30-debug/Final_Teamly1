using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Models;

public sealed record PublishedOffer(int Id, Terms Terms);
public sealed record PortfolioWork(string Title, string Url);

public sealed record ProviderProfileViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = "Choose a provider";
    public string Service { get; init; } = "";
    public string Description { get; init; } = "Return to provider search and open a registered provider profile.";
    public string Location { get; init; } = "";
    public double? Rating { get; init; }
    public decimal? Price { get; init; }
    public string PricingUnit { get; init; } = "package";
    public int PricingQuantity { get; init; } = 1;
    public bool Featured { get; init; }
    public List<PortfolioWork> Photos { get; init; } = [];
    public List<PortfolioWork> Videos { get; init; } = [];
    public List<PublishedOffer> Offers { get; init; } = [];
    /// <summary>Where this page was opened from, so the client goes back to the same place.</summary>
    public ProfileReturn Back { get; init; } = new();

    public PublishedOffer? Offer => Offers.FirstOrDefault();
    public string Rate => Offer?.Terms is { PerItem: true } ? "Priced by item" : (Offer?.Terms.Price ?? Price) is { } price ? $"{Show.Plain(price)} JOD / {(Offer?.Terms.Unit is { } unit ? Show.Unit(unit, 1) : Show.Unit(PricingUnit, PricingQuantity))}" : "Price on request";
}

/// <summary>Keeps the search filters or the tracked request while a provider is open.</summary>
public class ProfileReturn : ProviderFilter
{
    public string? ReturnTo { get; set; }
    public int? ProjectId { get; set; }
    public int? RequestId { get; set; }
    public int? OfferId { get; set; }
    public bool Tracking => ReturnTo == "tracking" && ProjectId > 0;
}

/// <summary>The time and quantity a visitor picked on the calendar.</summary>
public class SelectProviderViewModel : ProfileReturn
{
    [Range(1, int.MaxValue)] public int ProviderId { get; set; }
    public DateTime StartsAt { get; set; }
    [Range(1, 8760, ErrorMessage = "Choose a valid booking duration.")] public int DurationHours { get; set; }
    [Range(1, 100000, ErrorMessage = "Please choose a start time and quantity before continuing.")] public int Quantity { get; set; }
    [StringLength(300)] public string? DeliveryLocation { get; set; }
    [StringLength(1500)] public string? DeliveryNotes { get; set; }
    /// <summary>Answers to the provider's options as JSON: option position and value.</summary>
    [StringLength(20000)] public string? Choices { get; set; }
    public List<IFormFile> Photos { get; set; } = [];
}
