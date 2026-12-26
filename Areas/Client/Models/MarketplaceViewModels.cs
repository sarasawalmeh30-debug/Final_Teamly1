using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Routing;

namespace TEAMLY.Web.Areas.Client.Models;

/// <summary>The search and filters on Find Your Team. They travel in the page address.</summary>
public class ProviderFilter
{
    [StringLength(100)] public string? Q { get; set; }
    public string? Service { get; set; }
    public string? Location { get; set; }
    public decimal Rating { get; set; }
    /// <summary>price-low or price-high. Anything else keeps the plan order.</summary>
    public string? Sort { get; set; }

    public RouteValueDictionary Route(string? key = null, object? value = null)
    {
        var route = new RouteValueDictionary();
        if (!string.IsNullOrWhiteSpace(Q)) route["q"] = Q;
        if (!string.IsNullOrWhiteSpace(Service)) route["service"] = Service;
        if (!string.IsNullOrWhiteSpace(Location)) route["location"] = Location;
        if (Rating > 0) route["rating"] = Rating.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Sort is "price-low" or "price-high") route["sort"] = Sort;
        if (key is not null) route[key] = value;
        return route;
    }
}

public sealed record ProviderCard(int Id, string Name, string Service, double? Rating, string Location, decimal? Price, string PricingUnit, int PricingQuantity, int PlanTier, bool PerItem = false)
{
    public string[] Services => Service.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record TeamMember(int ProviderId, string Name, string Service, string Location, decimal? Price);
/// <summary>An open project that can receive more requests.</summary>
public sealed record OpenProject(int Id, string Name, string Location, decimal Budget);

public sealed record MarketplaceViewModel(ProviderFilter Filter, List<ProviderCard> Providers, int Directory, List<string> Services, List<TeamMember> Team,
    List<OpenProject> Projects, string ProjectName, int? DestinationId, string ClientLocation, bool SignedIn)
{
    public decimal Total => Team.Sum(x => x.Price ?? 0);
    public int Progress => Directory == 0 ? 0 : (int)Math.Round(100m * Team.Count / Directory, MidpointRounding.AwayFromZero);
    public OpenProject? Destination => Projects.FirstOrDefault(x => x.Id == DestinationId);
    public string Name => Destination?.Name ?? ProjectName;
    public string Location => (Destination?.Location ?? ClientLocation) is { Length: > 0 } place ? place : "Location not set";
    public string Budget => Show.Number(Destination?.Budget ?? Total) + " JOD";
}

/// <summary>The project name and destination shown beside the team.</summary>
public class TeamDraftViewModel
{
    [Required(ErrorMessage = "Enter a name for your project before sending the request."), StringLength(180)]
    public string Name { get; set; } = "";
    public int? DestinationId { get; set; }
}
