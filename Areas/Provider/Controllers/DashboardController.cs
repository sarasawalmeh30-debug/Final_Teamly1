using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

public sealed class DashboardController(TeamlyDbContext db, ProviderWorkspace workspace) : ProviderController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var profile = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId).Select(x => new
        {
            x.Id, x.DisplayBusinessName, x.ProviderType, x.ServiceCategory, x.Description, x.Location, x.StartingPrice, Account = x.User.DisplayName,
            Portfolio = x.Portfolio.Any(p => p.IsPublished)
        }).SingleOrDefaultAsync();
        if (profile is null) return NotFound();
        static bool Has(string? value) => !string.IsNullOrWhiteSpace(value);
        var name = Has(profile.Account) ? profile.Account : Has(profile.DisplayBusinessName) ? profile.DisplayBusinessName : "Provider";
        return View(new DashboardViewModel(name.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0], profile.ProviderType == "Company",
        [
            ("Business name", Has(profile.DisplayBusinessName)), ("Service category", Has(profile.ServiceCategory)), ("Description", Has(profile.Description)),
            ("Service location", Has(profile.Location)), ("Starting price", profile.StartingPrice != null), ("Portfolio", profile.Portfolio)
        ], await workspace.Requests(UserId), await Unread(), await workspace.Insights(profile.Id)));
    }

    /// <summary>The account name and the number on the bell in the side menu.</summary>
    [HttpGet]
    public async Task<IActionResult> Menu()
    {
        var profile = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId)
            .Select(x => new { x.DisplayBusinessName, x.ProviderType, x.User.DisplayName }).SingleOrDefaultAsync();
        return profile is null ? NotFound() : Json(new
        {
            name = profile.DisplayBusinessName.Length > 0 ? profile.DisplayBusinessName : profile.DisplayName,
            company = profile.ProviderType == "Company", unread = await Unread()
        });
    }

    private Task<int> Unread() => db.Notifications.CountAsync(x => x.UserId == UserId && x.ReadAt == null);
}
