using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Models;

/// <summary>The membership in force and how much of it is used this month.</summary>
public sealed record PlanUsage(string Plan, bool Chosen, DateTime? EndsAt, int? Limit, int Used)
{
    public bool Full => Limit is { } limit && Used >= limit;
    public bool CanRenew => EndsAt is { } end && end <= DateTime.UtcNow.AddDays(ProviderPlans.RenewalDays);
}

public sealed record DashboardViewModel(string FirstName, bool Company, List<(string Label, bool Done)> Profile, List<ProviderRequest> Requests, int Unread, Insights? Insights)
{
    public int Pending => Requests.Count(x => x.Status == RequestStatus.Pending);
    public int Accepted => Requests.Count(x => x.Status == RequestStatus.Accepted);
    public int Closed => Requests.Count - Pending - Accepted;
    public int Score => (int)Math.Round(100.0 * Profile.Count(x => x.Done) / Profile.Count, MidpointRounding.AwayFromZero);
    public string Hint
    {
        get
        {
            var missing = Profile.Where(x => !x.Done).ToList();
            return missing.Count switch
            {
                0 => "All profile details are complete.",
                1 => $"One step left. Add your {missing[0].Label.ToLowerInvariant()}.",
                _ => $"{missing.Count} details left to complete your profile."
            };
        }
    }
    public double Share(int count) => Requests.Count == 0 ? 0 : count * 100.0 / Requests.Count;
}

/// <summary>Business plan numbers for the last 30 days.</summary>
public sealed record Insights(int Received, int? AcceptanceRate, double? ReplyHours, int ReturningClients, double? Rating);

/// <summary>A client request as the provider sees it.</summary>
public sealed record ProviderRequest(int Id, int ProjectId, string Project, string Client, string Service, string Provider, RequestStatus Status,
    string? Message, string? Notes, string ProjectLocation, string? DeliveryLocation, decimal? Budget, DateTime? EventDate, DateTime CreatedAt,
    DateTime? ResponseDueAt, DateTime? ScheduledFor, int Hours, int Packages, int? BookingId, int? ConversationId, string? RejectionReason,
    List<(string Name, string Status)> Team, bool TeamReady)
{
    /// <summary>What the client chose from this provider's options, and pictures of the style they want.</summary>
    public bool PerItem { get; init; }
    public ClientChoices Choices { get; init; } = new([], []);

    // Notes written by TEAMLY itself, which can be translated. A provider's own words stay as written.
    public static readonly string[] SystemReasons = ["Provider rejected the request.", "The provider confirmed an overlapping booking."];

    public string Tab => Status switch { RequestStatus.Pending => "new", RequestStatus.Expired => "expired", _ => "previous" };
    public string Label => Status == RequestStatus.Pending ? "New request" : Status.ToString();
    public string Badge => Status switch { RequestStatus.Pending => "status-new", RequestStatus.Accepted => "status-accepted", RequestStatus.Rejected => "status-rejected", _ => "status-expired" };
    public string Money => Budget is { } value ? Show.Plain(value) + " JOD" : "Not specified";
    public string Location => FirstOf(DeliveryLocation, ProjectLocation, "Not specified");
    public string Date => (ScheduledFor ?? EventDate) is { } at ? Show.Local(at).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) : "Not specified";
    public string Time => ScheduledFor is { } at ? Show.Time(at) : "Not specified";
    private static string FirstOf(params string?[] values) => values.First(x => !string.IsNullOrWhiteSpace(x))!;
}

public sealed record ClientChoices(List<ClientChoice> Rows, List<int> Photos)
{
    public bool Any => Rows.Count > 0 || Photos.Count > 0;
}

public sealed record RequestsPageViewModel(List<ProviderRequest> Rows, bool Company, PlanUsage Plan)
{
    public string Tab { get; init; } = "new";
    /// <summary>The request whose popup is open, and the refused answer in it.</summary>
    public int? Open { get; init; }
    public string? Error { get; init; }
    public string? ReasonError { get; init; }
    public string? Reason { get; init; }
    /// <summary>The refused check-in, so its popup opens again with what was written.</summary>
    public CheckInForm? CheckIn { get; init; }
    public string? CheckInError { get; init; }
    /// <summary>The projects this provider was accepted on.</summary>
    public List<ProviderRequest> Projects => Rows.Where(x => x.Status == RequestStatus.Accepted).DistinctBy(x => x.ProjectId).ToList();
}

/// <summary>How a project is going, sent to the TEAMLY team.</summary>
public sealed class CheckInForm
{
    public static readonly Dictionary<string, string> Moods = new()
    {
        ["going-well"] = "Everything is going well", ["concern"] = "I have a concern", ["help"] = "I need help"
    };

    [Required] public string Mood { get; set; } = "";
    public int? ProjectId { get; set; }
    [StringLength(1000, ErrorMessage = "Keep the message within 1000 characters.")] public string? Message { get; set; }
}

public sealed record RequestDialog(ProviderRequest Request, RequestsPageViewModel Page)
{
    public bool Open => Page.Open == Request.Id;
}

public sealed partial record ProviderNotice(int Id, string Kind, string Title, string Body, string? Link, DateTime CreatedAt, bool Read)
{
    /// <summary>Older payment notices are shown with the same wording as new ones.</summary>
    public string Title { get; init; } = Title.Replace("· sandbox", "· paid");

    public string Icon => Kind switch
    {
        "project-request" => "fa-inbox", "message" => "fa-comment-o", "demo-payment" => "fa-credit-card", "company-team-response" or "company-team-ready" => "fa-users", "support-reply" => "fa-envelope-o", _ => "fa-bell-o"
    };

    /// <summary>Where the notification leads, and the words on its button.</summary>
    public (string Label, string Url) Action
    {
        get
        {
            if (Link is ['/', not '/' and not '\\', ..]) return (Kind == "project-request" ? "View request" : "Open related page", Link);
            return Kind switch
            {
                "message" => ("Open project chat", "/Client/Conversation/Index?role=provider" + Number(AboutNumber(), "&projectId=")),
                "demo-payment" => ("View subscription", "/Provider/Subscription/Index"),
                "company-team-response" or "company-team-ready" => ("Review team approvals", "/Company/Team/Index" + Number(RequestNumber(), "?requestId=")),
                "support-reply" => ("Write to us again", "/Provider/Requests/Index#checkin"),
                "seed-welcome" => ("View your profile", "/Provider/Profile/Index"),
                _ => ("View requests", "/Provider/Requests/Index")
            };
        }
    }

    private string Number(Regex pattern, string prefix) => pattern.Match(Body) is { Success: true } match ? prefix + match.Groups[1].Value : "";
    [GeneratedRegex(@"about\s+(\d+)", RegexOptions.IgnoreCase)] private static partial Regex AboutNumber();
    [GeneratedRegex(@"request\s+#?(\d+)", RegexOptions.IgnoreCase)] private static partial Regex RequestNumber();
}

public sealed record NoticesPageViewModel(List<ProviderNotice> Rows, int Page, int Pages, int Total, int Unread);

/// <summary>One plan card, with what its button does for this provider now.</summary>
public sealed record PlanCard(string Name, decimal Price, bool Current, bool CanRenew, bool Locked)
{
    public string Key => Name.ToLowerInvariant();
    public bool Free => Price == 0;
    public string PriceText => PlanCard.Money(Price);
    public bool Disabled => Locked || Current && !Free && !CanRenew;
    public string Button => CanRenew ? "Renew for one month" : Locked ? "Available when your plan ends"
        : Current ? Free ? "Open Provider Dashboard" : "Current plan" : $"Choose {Name}";
    public static string Money(decimal price) => "JOD " + price.ToString(price % 1 == 0 ? "0" : "0.00", System.Globalization.CultureInfo.InvariantCulture);
}

public sealed record SubscriptionViewModel(bool Company, PlanUsage Usage, List<PlanCard> Plans, bool Onboarding)
{
    public PlanCard this[string name] => Plans.Single(x => x.Name == name);
}

/// <summary>What the checkout page shows. The test payment itself stays in the JoPACC API.</summary>
public sealed record CheckoutViewModel(bool Company, PlanCard? Plan, int SubscriptionId, string? Notice, bool Info, bool Ready, bool Onboarding);

public class ExperienceViewModel
{
    [StringLength(100)] public string? Project { get; set; }
    [StringLength(100)] public string? Role { get; set; }
    [StringLength(80)] public string? Period { get; set; }
    [StringLength(500)] public string? Description { get; set; }
    public bool Empty => string.IsNullOrWhiteSpace(Project + Role + Period + Description);
}

public class ProviderProfileForm
{
    [Required(ErrorMessage = "Enter your full name or company name."), StringLength(160)] public string DisplayName { get; set; } = "";
    [StringLength(120)] public string? Tagline { get; set; }
    [Required(ErrorMessage = "Enter your service location."), StringLength(160)] public string Location { get; set; } = "";
    [Required(ErrorMessage = "Choose a service."), StringLength(600)] public string Service { get; set; } = "";
    [StringLength(250)] public string? AdditionalServices { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
    [Range(0, 100000000, ErrorMessage = "Enter a valid price of zero or more.")] public decimal? StartingPrice { get; set; }
    [Required(ErrorMessage = "Choose what the price covers."), RegularExpression("^(hour|photo|video|favor|item|package)$", ErrorMessage = "Choose what the price covers.")] public string PricingUnit { get; set; } = "package";
    [Range(1, int.MaxValue, ErrorMessage = "Enter a whole quantity of at least 1.")] public int PricingQuantity { get; set; } = 1;
    public List<ExperienceViewModel> Experience { get; set; } = [];
    /// <summary>Portfolio changes: items to delete, links to add and files to upload.</summary>
    public List<int> Removed { get; set; } = [];
    public List<string> Links { get; set; } = [];
    public List<IFormFile> Files { get; set; } = [];
}

public sealed partial record PortfolioEntry(int Id, string Title, string Description, string Url)
{
    public string Kind => Show.IsVideo(Url) ? "video" : ImageFile().IsMatch(Url) ? "image" : "link";
    [GeneratedRegex(@"\.(jpe?g|png|webp)(?:$|[?#])", RegexOptions.IgnoreCase)] private static partial Regex ImageFile();
}

public sealed record ReviewEntry(string Client, int Rating, string Comment);

public sealed partial record ProfilePageViewModel(bool Company, string Name, List<PortfolioEntry> Portfolio, List<(string Name, string Position)> Team,
    List<ReviewEntry> Reviews, List<string> Services, ProviderProfileForm Saved)
{
    /// <summary>The form to show. It differs from the saved profile only after a refused save.</summary>
    public ProviderProfileForm Form { get; init; } = Saved;
    public bool Editing { get; init; }
    /// <summary>The approved terms of each service. They hold every price the provider entered.</summary>
    public List<Terms> Prices { get; init; } = [];
    public bool PricesFromTerms => ProviderProfile.SetsPrice(Prices);
    public double Rating => Reviews.Count == 0 ? 0 : Reviews.Average(x => x.Rating);
    public static string Stars(double value) => new string('★', (int)Math.Round(value, MidpointRounding.AwayFromZero)).PadRight(5, '☆');
    /// <summary>Contact details stay out of public text, so clients book through TEAMLY.</summary>
    public static string Public(string? text) => Phone().Replace(Email().Replace(text ?? "", "[contact details hidden]"), "[contact details hidden]");
    [GeneratedRegex(@"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase)] private static partial Regex Email();
    [GeneratedRegex(@"\+?\d[\d .()/-]{7,}\d")] private static partial Regex Phone();
}
