using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Controllers;

public class HomeController(IWebHostEnvironment environment, TeamlyDbContext db, ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var homeFile = Path.Combine(environment.WebRootPath, "home_page", "home.html");
        var markup = System.IO.File.ReadAllText(homeFile)
            .Replace("<head>", "<head>\n    <base href=\"/home_page/\">", StringComparison.OrdinalIgnoreCase);
        ViewBag.Stats = await Stats(cancellationToken);
        ViewBag.Services = await Services(cancellationToken);
        return View("Index", markup);
    }

    private async Task<HomeStats?> Stats(CancellationToken cancellationToken)
    {
        try
        {
            return new HomeStats(
                await db.ProviderProfiles.CountAsync(p => p.IsActive && p.ApprovalStatus == "Approved", cancellationToken),
                await db.ServiceCategories.CountAsync(s => s.IsActive, cancellationToken),
                await db.Projects.CountAsync(p => p.Status != ProjectStatus.Draft && p.Status != ProjectStatus.Cancelled, cancellationToken),
                await db.Reviews.AverageAsync(r => (double?)r.Rating, cancellationToken));
        }
        catch (SqlException exception)
        {
            // The home page still opens without its figures.
            logger.LogWarning(exception, "Home page figures are unavailable.");
            return null;
        }
    }

    private static readonly (string Name, string Photo, string About)[] Known =
    [
        ("Photography", "photography2", "Find professionals to capture your important moments."),
        ("Videography", "videography", "Turn your ideas and moments into memorable videos."),
        ("Event Staff", "staff", "Hire professional event staff, hosts, ushers, and guest reception teams"),
        ("Event Planners", "planner", "Find event planners to organize your celebration from start to finish."),
        ("Favors & Gifts", "Gifts", "Discover personalized favors,unique giveaways to make every celebration memorable"),
        ("Decoration", "Decoration", "Find creative professionals to shape your space."),
        ("Catering", "Catering", "Discover food and catering services for your project."),
        ("Music & DJ", "DJ_music", "Find music services that fit your project's atmosphere."),
        ("Video Editing", "video_edit", "Turn footage into great stories."),
        ("Special Effects", "effect", "Make your event unforgettable with stunning special effects")
    ];

    /// <summary>The active services, the best known first. A new service shows its own photo and description.</summary>
    private async Task<IReadOnlyList<HomeService>> Services(CancellationToken cancellationToken)
    {
        try
        {
            var rows = await db.ServiceCategories.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name)
                .Select(s => new { s.Id, s.Name, s.Slug, s.Description }).ToListAsync(cancellationToken);
            return rows.OrderBy(s => Array.FindIndex(Known, k => k.Name == s.Name) is >= 0 and var place ? place : int.MaxValue)
                .Select(s =>
                {
                    var known = Known.FirstOrDefault(k => k.Name == s.Name);
                    var about = known.About ?? (string.IsNullOrWhiteSpace(s.Description) ? "Explore providers for this service." : s.Description);
                    return new HomeService(s.Name, ServicePhotos.Url(environment.WebRootPath, s.Id, s.Slug) ?? $"/img/{known.Photo ?? "Halls"}.jpeg", about);
                }).ToList();
        }
        catch (SqlException exception)
        {
            logger.LogWarning(exception, "Home page services are unavailable.");
            return Known.Select(k => new HomeService(k.Name, $"/img/{k.Photo}.jpeg", k.About)).ToList();
        }
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

public sealed record HomeStats(int Providers, int Services, int Projects, double? Rating);
public sealed record HomeService(string Name, string Photo, string About);
