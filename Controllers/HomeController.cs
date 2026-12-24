using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Controllers;

public class HomeController(IWebHostEnvironment environment, TeamlyDbContext db, ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var homeFile = Path.Combine(environment.WebRootPath, "home_page", "home.html");
        var markup = System.IO.File.ReadAllText(homeFile)
            .Replace("<head>", "<head>\n    <base href=\"/home_page/\">", StringComparison.OrdinalIgnoreCase);
        ViewBag.Stats = await Stats(cancellationToken);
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
