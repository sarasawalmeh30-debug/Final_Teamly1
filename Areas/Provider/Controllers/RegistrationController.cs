using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Controllers;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

/// <summary>Registration of individual and company providers: account, pricing, services, portfolio and terms in one form.</summary>
[Area("Provider"), AllowAnonymous]
public sealed class RegistrationController(TeamlyDbContext db, Accounts accounts, IWebHostEnvironment environment) : PageController
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [HttpGet]
    public Task<IActionResult> Index() => Page();

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(PortfolioFiles.RequestLimit)]
    public async Task<IActionResult> Index(ProviderRegistrationForm form, CancellationToken ct)
    {
        if (form.Company && (form.Representative?.Trim().Length ?? 0) < 2)
            ModelState.AddModelError(nameof(form.Representative), "Enter the authorized representative's name.");
        if (!form.Files.Any(file => file.ContentType.StartsWith("image/")))
            ModelState.AddModelError(nameof(form.Files), "Add at least one photo and no more than 12 portfolio files.");
        else if (PortfolioFiles.Refuse(form.Files) is { } problem) ModelState.AddModelError(nameof(form.Files), problem);
        if (ReadTerms(form.Terms) is not { } terms)
        {
            terms = [];
            ModelState.TryAddModelError(nameof(form.Terms), "Complete the price, deposit and policies for every selected service.");
        }
        if (ModelState.IsValid)
        {
            var (refused, filesSaved) = await accounts.RegisterProvider(new(form.Company, form.Name, form.Representative, form.Email, form.Password, form.Phone,
                form.Location, form.Services, form.Description, terms, form.Files), ct);
            if (refused is null)
            {
                var next = "/Provider/Terms/Index" + (filesSaved ? "" : "?portfolioUpload=failed");
                return Done(() => LocalRedirect(next), new { next });
            }
            ModelState.AddModelError(refused.Field, refused.Message);
        }
        // The page keeps the photos and the answers of every step, and shows each error beside its field.
        if (WantsData)
            return Conflict(new
            {
                error = FormErrors,
                errors = ModelState.Where(x => x.Value!.Errors.Count > 0).ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray())
            });
        return await Page();
    }

    private static Terms[]? ReadTerms(string? json)
    {
        try { return JsonSerializer.Deserialize<Terms[]>(json ?? "", Json); }
        catch (JsonException) { return null; }
    }

    private async Task<IActionResult> Page()
    {
        var services = await db.ServiceCategories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Slug }).ToListAsync();
        return View("Index", services.Select(x => new ServiceChoice(x.Name.Trim(), ServicePhotos.Url(environment.WebRootPath, x.Id, x.Slug))).ToList());
    }
}
