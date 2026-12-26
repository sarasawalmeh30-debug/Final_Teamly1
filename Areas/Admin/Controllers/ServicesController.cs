using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Admin.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class ServicesController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records, IWebHostEnvironment environment) : AdminController(users)
{
    public async Task<IActionResult> Index() => View(await Page(new ServiceFormViewModel()));

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Create(ServiceFormViewModel form)
    {
        var name = form.Name?.Trim() ?? "";
        var category = await db.ServiceCategories.FirstOrDefaultAsync(x => x.Name.ToLower() == name.ToLower());
        if (category?.IsActive == true) ModelState.AddModelError("Name", "A service with this name already exists.");
        byte[]? photo = null;
        if (form.Image is not null && (photo = await ServicePhotos.Prepare(form.Image)) is null)
            ModelState.AddModelError("Image", "Choose a valid JPG, PNG or WEBP up to 5 MB and 20 megapixels.");
        if (!ModelState.IsValid)
        {
            var page = FromAssistant ? null : await Page(form);
            return Refused(() => View(nameof(Index), page));
        }

        if (category is null)
        {
            var baseSlug = System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (baseSlug.Length == 0) baseSlug = "service";
            var slug = baseSlug;
            for (var suffix = 2; await db.ServiceCategories.AnyAsync(x => x.Slug == slug); suffix++) slug = $"{baseSlug}-{suffix}";
            category = new ServiceCategory { Name = name, Slug = slug };
            db.ServiceCategories.Add(category);
        }
        category.IsActive = true;
        category.Description = form.Description?.Trim() ?? "";
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        if (photo is not null) await SavePhoto(category.Id, photo);
        await transaction.CommitAsync();
        TempData["Message"] = $"{category.Name} is now on the homepage and in provider registration.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await db.ServiceCategories.SingleOrDefaultAsync(x => x.Id == id);
        if (category is null) return NotFound();
        var providers = await db.ProviderProfiles.AsNoTracking().Where(x => x.ServiceCategoryId == id || x.ServiceCategory.Contains(category.Name))
            .Select(x => new { x.ServiceCategory, x.ServiceCategoryId }).ToListAsync();
        var assigned = providers.Count(x => x.ServiceCategoryId == id || x.ServiceCategory
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Contains(category.Name, StringComparer.OrdinalIgnoreCase));
        if (assigned > 0)
        {
            var error = $"This service cannot be deleted because {assigned} provider account(s) currently offer it. Remove the service from those provider profiles first.";
            ModelState.AddModelError("", error);
            return Refused(() => { TempData["Error"] = error; return RedirectToAction(nameof(Index)); });
        }
        // Projects and bookings keep pointing at the record, so it is hidden instead of removed.
        category.IsActive = false;
        await db.SaveChangesAsync();
        TempData["Message"] = $"{category.Name} was removed from new registrations.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var category = await db.ServiceCategories.SingleOrDefaultAsync(x => x.Id == id);
        if (category is null) return NotFound();
        category.IsActive = true;
        await db.SaveChangesAsync();
        TempData["Message"] = $"{category.Name} is available again.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<ServicesPageViewModel> Page(ServiceFormViewModel form)
    {
        var providers = await records.Providers();
        List<ServiceProviderName> Offering(string service) => providers.Where(p => p.Services.Contains(service, StringComparer.OrdinalIgnoreCase))
            .Select(p => new ServiceProviderName(p.Id, p.Name, p.Type == "company")).ToList();
        var groups = (await db.ServiceCategories.AsNoTracking().ToListAsync()).Select(x => new ServiceGroup(x.Id, x.Name, x.Description, x.IsActive,
            ServicePhotos.Url(environment.WebRootPath, x.Id, x.Slug), Offering(x.Name))).ToList();
        // Older provider profiles can name a service that has no catalog record.
        groups.AddRange(providers.SelectMany(p => p.Services).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(name => !groups.Any(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase))).ToList()
            .Select(name => new ServiceGroup(null, name, "", true, null, Offering(name))));
        return new ServicesPageViewModel(groups.OrderBy(x => x.Name, StringComparer.InvariantCultureIgnoreCase).ToList(), form);
    }

    private async Task SavePhoto(int id, byte[] photo)
    {
        var path = ServicePhotos.PathFor(environment.WebRootPath, id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            await System.IO.File.WriteAllBytesAsync(temp, photo);
            System.IO.File.Move(temp, path, true);
        }
        finally { System.IO.File.Delete(temp); }
    }
}
