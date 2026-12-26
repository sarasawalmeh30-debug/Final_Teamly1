using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

public sealed class ProfileController(TeamlyDbContext db, PortfolioFiles portfolio) : ProviderController
{
    [HttpGet]
    public async Task<IActionResult> Index() => await Load() is { } page ? View(page) : NotFound();

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(PortfolioFiles.RequestLimit)]
    public async Task<IActionResult> Index(ProviderProfileForm form, CancellationToken ct)
    {
        var profile = await db.ProviderProfiles.Include(x => x.Experiences).Include(x => x.Offers).SingleOrDefaultAsync(x => x.UserId == UserId, ct);
        if (profile is null) return NotFound();
        form.Experience.RemoveAll(x => x.Empty);
        if (PortfolioFiles.Refuse(form.Files) is { } problem) ModelState.AddModelError(nameof(form.Files), problem);
        if (form.Links.Any(link => !WebLink(link))) ModelState.AddModelError(nameof(form.Links), "Enter a valid video link beginning with http:// or https://.");
        if (!ModelState.IsValid) return View((await Load())! with { Form = form, Editing = true });

        await SetService(profile, form.Service);
        profile.DisplayBusinessName = form.DisplayName.Trim(); profile.Location = form.Location.Trim(); profile.Description = form.Description?.Trim() ?? "";
        profile.Tagline = form.Tagline?.Trim(); profile.AdditionalServices = form.AdditionalServices?.Trim();
        if (!ProviderProfile.SetsPrice(profile.Offers.Where(o => o.State == "Approved").Select(o => o.Terms).ToList()))
            (profile.StartingPrice, profile.PricingUnit, profile.PricingQuantity) = (form.StartingPrice, form.PricingUnit, form.PricingQuantity);
        db.ProviderExperiences.RemoveRange(profile.Experiences);
        db.ProviderExperiences.AddRange(form.Experience.Select((x, index) => new ProviderExperience
        {
            ProviderProfileId = profile.Id, SortOrder = index, Project = x.Project?.Trim() ?? "", Role = x.Role?.Trim() ?? "",
            Period = x.Period?.Trim() ?? "", Description = x.Description?.Trim() ?? ""
        }));
        await db.SaveChangesAsync(ct);
        if (form.Removed.Count > 0) await portfolio.Remove(profile.Id, form.Removed, ct);
        if (form.Files.Count > 0) await portfolio.Save(profile.Id, form.Files, ct);
        if (form.Links.Count > 0)
        {
            var next = await db.PortfolioItems.Where(x => x.ProviderProfileId == profile.Id).MaxAsync(x => (int?)x.SortOrder, ct) + 1 ?? 0;
            db.PortfolioItems.AddRange(form.Links.Select((link, index) => new PortfolioItem { ProviderProfileId = profile.Id, Title = "Video link", AssetUrl = link.Trim(), SortOrder = next + index }));
            await db.SaveChangesAsync(ct);
        }
        TempData["Saved"] = "Your profile was saved.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Changes the main details only and leaves the rest of the profile as it is. Sara uses it.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Details([Required, StringLength(160)] string displayName, [Required, StringLength(160)] string location,
        [StringLength(2000)] string? description, [Range(0, 100000000)] decimal? startingPrice)
    {
        if (!ModelState.IsValid) return Conflict(new { error = FormErrors });
        if (await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId) is not { } profile) return NotFound();
        profile.DisplayBusinessName = displayName.Trim(); profile.Location = location.Trim();
        profile.Description = description?.Trim() ?? ""; profile.StartingPrice = startingPrice;
        await db.SaveChangesAsync();
        return Done(() => RedirectToAction(nameof(Index)));
    }

    private async Task SetService(ProviderProfile profile, string name)
    {
        name = name.Trim();
        if (name == profile.ServiceCategory) return;
        var category = await db.ServiceCategories.FirstOrDefaultAsync(x => x.Name == name || x.Slug == name);
        profile.ServiceCategory = category?.Name ?? name; profile.ServiceCategoryId = category?.Id;
    }

    private static bool WebLink(string? link) => link is { Length: <= 500 } && Uri.TryCreate(link.Trim(), UriKind.Absolute, out var url) && url.Scheme is "http" or "https";

    private async Task<ProfilePageViewModel?> Load()
    {
        var x = await db.ProviderProfiles.AsNoTracking().AsSplitQuery().Include(p => p.Experiences).Include(p => p.Portfolio).Include(p => p.Employees).Include(p => p.Offers)
            .Include(p => p.Reviews).ThenInclude(r => r.Reviewer).SingleOrDefaultAsync(p => p.UserId == UserId);
        if (x is null) return null;
        var services = await db.ServiceCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => c.Name).ToListAsync();
        // A company can offer several services at once, which are saved as one list.
        if (x.ServiceCategory.Length > 0 && !services.Contains(x.ServiceCategory)) services.Insert(0, x.ServiceCategory);
        return new(x.ProviderType == "Company", x.DisplayBusinessName,
            x.Portfolio.Where(p => p.IsPublished).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => new PortfolioEntry(p.Id, p.Title, p.Description ?? "", p.AssetUrl)).ToList(),
            x.Employees.Where(e => e.IsActive).OrderBy(e => e.Name).Select(e => (e.Name, e.Position)).ToList(),
            x.Reviews.OrderByDescending(r => r.CreatedAt).Select(r => new ReviewEntry(r.Reviewer.DisplayName, r.Rating, r.Comment)).ToList(), services,
            new ProviderProfileForm
            {
                DisplayName = x.DisplayBusinessName, Tagline = x.Tagline, Location = x.Location, Service = x.ServiceCategory, AdditionalServices = x.AdditionalServices,
                Description = x.Description, StartingPrice = x.StartingPrice, PricingUnit = x.PricingUnit, PricingQuantity = Math.Max(1, x.PricingQuantity),
                Experience = x.Experiences.OrderBy(e => e.SortOrder).Select(e => new ExperienceViewModel { Project = e.Project, Role = e.Role, Period = e.Period, Description = e.Description }).ToList()
            })
        {
            Prices = x.Offers.Where(o => o.State == "Approved").OrderByDescending(o => o.Id).Select(o => o.Terms).DistinctBy(t => t.Service).OrderBy(t => t.Service).ToList()
        };
    }
}
