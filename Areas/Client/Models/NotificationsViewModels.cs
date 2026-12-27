using System.Text.RegularExpressions;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Models;

public sealed partial record NotificationItem(int Id, string Kind, string Title, string Body, string? Link, DateTime CreatedAt, bool Read)
{
    /// <summary>Older payment notices are shown with the same wording as new ones.</summary>
    public string Title { get; init; } = Title.Replace("· sandbox", "· paid");

    public string Icon => Kind switch
    {
        "request-response" => "fa-check-circle", "request-expired" => "fa-clock-o", "message" => "fa-comment-o", "demo-payment" => "fa-credit-card", "support-reply" => "fa-envelope-o", _ => "fa-bell-o"
    };

    /// <summary>Where the notification leads, and the words on its button.</summary>
    public (string Label, string Url) Action
    {
        get
        {
            if (Link is ['/', not '/' and not '\\', ..]) return ("View details", Link);
            const string tracking = "/Client/Tracking/Index", market = "/Client/Marketplace/Index";
            return Kind switch
            {
                "booking-conflict" => ("Choose another time", market),
                "request-expired" => ("Choose another provider", market),
                "request-response" when Title.Contains("accepted", StringComparison.OrdinalIgnoreCase) => ("Open project chat", Chat(ProjectNumber().Match(Body))),
                "message" => ("Open messages", Chat(AboutNumber().Match(Body))),
                "support-reply" => ("Write to us again", "/Client/Help/Index"),
                "demo-payment" => ("View payment", "/Client/Payment/Index"),
                _ => ("View project tracking", tracking)
            };
        }
    }

    private static string Chat(Match project) => "/Client/Conversation/Index" + (project.Success ? "?projectId=" + project.Groups[1].Value : "");
    [GeneratedRegex(@"project\s*#?\s*(\d+)", RegexOptions.IgnoreCase)] private static partial Regex ProjectNumber();
    [GeneratedRegex(@"about\s+(\d+)", RegexOptions.IgnoreCase)] private static partial Regex AboutNumber();
}

public sealed record NotificationsPageViewModel(List<NotificationItem> Rows, int Page, int Pages, int Total, int Unread, int PageSize)
{
    public int First => (Page - 1) * PageSize + 1;
    /// <summary>Page numbers to show. Zero stands for a gap.</summary>
    public IEnumerable<int> Numbers()
    {
        var start = Math.Max(1, Math.Min(Page - 1, Pages - 2));
        var last = 0;
        foreach (var n in new[] { 1, start, start + 1, start + 2, Pages }.Where(n => n <= Pages).Distinct())
        {
            if (n > last + 1) yield return 0;
            yield return last = n;
        }
    }
}
