using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>A provider's public profile. Guests can pick a time and sign in later to send it.</summary>
[AllowAnonymous]
public sealed class ProviderProfileController(TeamlyDbContext db, ClientTeam team, ProjectWorkflowService workflow) : ClientController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? providerId, ProfileReturn back)
    {
        ModelState.Clear();
        var provider = await db.ProviderProfiles.AsNoTracking().Where(x => x.Id == providerId && x.IsActive).Select(x => new
        {
            x.Id, x.DisplayBusinessName, x.Location, x.Description, x.StartingPrice, x.PricingUnit, x.PricingQuantity,
            Service = x.ServiceCategory != "" ? x.ServiceCategory : x.Category != null ? x.Category.Name : "",
            Rating = x.Reviews.Select(r => (double?)r.Rating).Average(),
            Portfolio = x.Portfolio.Where(p => p.IsPublished).OrderBy(p => p.SortOrder).Select(p => new PortfolioWork(p.Title, p.AssetUrl)).ToList()
        }).SingleOrDefaultAsync();
        if (provider is null) return View(new ProviderProfileViewModel { Back = back });
        // A replacement from Tracking must keep the service that was requested.
        var offers = await db.Offers.AsNoTracking().Where(x => x.ProviderId == provider.Id && x.State == "Approved" && x.ServiceCategory.IsActive
            && (back.ReturnTo != "tracking" || back.OfferId == null || x.Id == back.OfferId)).OrderBy(x => x.Id).ToListAsync();
        return View(new ProviderProfileViewModel
        {
            Id = provider.Id, Name = provider.DisplayBusinessName, Service = provider.Service, Location = provider.Location, Description = provider.Description,
            Rating = provider.Rating, Price = provider.StartingPrice, PricingUnit = provider.PricingUnit ?? "package", PricingQuantity = Math.Max(1, provider.PricingQuantity),
            Featured = await ProviderPlans.Tier(db, provider.Id) == 2, Back = back,
            Photos = provider.Portfolio.Where(x => !Show.IsVideo(x.Url)).ToList(), Videos = provider.Portfolio.Where(x => Show.IsVideo(x.Url)).ToList(),
            Offers = offers.Select(x => new PublishedOffer(x.Id, x.Terms with { Options = ServiceOptions.For(x.Terms) })).ToList()
        });
    }

    /// <summary>Booked times for one month of the calendar.</summary>
    [HttpGet]
    public async Task<IActionResult> Availability(int id, DateTime from, DateTime to)
    {
        if (!await db.ProviderProfiles.AnyAsync(x => x.Id == id && x.IsActive)) return NotFound();
        var start = from.ToUniversalTime(); var end = to.ToUniversalTime();
        if (end <= start || end - start > TimeSpan.FromDays(62)) return BadRequest(new { error = "Choose a valid availability date range." });
        var booked = await db.ProjectRequests.AsNoTracking()
            .Where(x => x.ProviderProfileId == id && x.Status == RequestStatus.Accepted && x.ScheduledFor != null
                && x.ScheduledFor < end && x.ScheduledFor.Value.AddHours(x.ScheduledDurationHours) > start)
            .Select(x => new { At = x.ScheduledFor!.Value, Hours = x.ScheduledDurationHours }).ToListAsync();
        var blocked = await db.ProviderBusyTimes.AsNoTracking()
            .Where(x => x.ProviderProfileId == id && x.StartUtc < end && x.StartUtc.AddHours(x.DurationHours) > start)
            .Select(x => new { At = x.StartUtc, Hours = x.DurationHours }).ToListAsync();
        return Json(booked.Concat(blocked).Distinct().OrderBy(x => x.At)
            .Select(x => new { startsAt = DateTime.SpecifyKind(x.At, DateTimeKind.Utc), hours = x.Hours }));
    }

    /// <summary>
    /// Saves the picked provider and time. The calendar sends this form in place, so a refused time
    /// comes back as a message and the client keeps what is already filled in.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(45_000_000)]
    public async Task<IActionResult> Select(SelectProviderViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Conflict(new { error = FormErrors });
        if (User.Identity?.IsAuthenticated == true && !IsClient)
            return Conflict(new { error = "Please sign in with a client account to select a provider." });
        var startsAt = form.StartsAt.ToUniversalTime();
        if (startsAt <= DateTime.UtcNow) return Conflict(new { error = "Choose a future time and a valid duration." });
        var provider = await db.ProviderProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == form.ProviderId && x.IsActive);
        if (provider is null) return Conflict(new { error = "Provider not found." });
        var offers = await db.Offers.Where(x => x.ProviderId == provider.Id && x.State == "Approved" && x.ServiceCategory.IsActive).ToListAsync(ct);
        var offer = offers.FirstOrDefault(x => x.Id == form.OfferId);
        if (offer is null && (form.OfferId is not null || offers.Count > 0))
            return Conflict(new { error = "Review the current service terms on the provider profile." });
        List<ClientChoice> choices = [];
        if (offer is not null && !ServiceOptions.TryRead(offer.Terms, form.Choices, out choices))
            return Conflict(new { error = "Check your service choices and try again." });
        var perItem = offer?.Terms.PerItem == true;
        // When each hall has its own price, the total is not complete without one.
        if (perItem && offer!.Terms.Price == 0 && offer.Terms.Options?.FirstOrDefault(x => x.Kind == ServiceOption.Choice && x.Choices?.Any(c => c.Price > 0) == true
            && choices.All(c => c.Label != x.Label)) is { } missing)
            return Conflict(new { error = missing.Label == "Hall" ? "Choose the hall you want." : "Choose one of the options with a price." });
        if (perItem && (offer!.Terms with { Extras = choices.Sum(x => x.Price) }).Due() <= 0)
            return Conflict(new { error = "Choose at least one item with a price." });
        List<RequestPhoto> photos = [];
        if (offer is not null && ServiceOptions.For(offer.Terms).Any(x => x.Kind == ServiceOption.Photos))
        {
            if (form.Photos.Count > ServiceOptions.MaxPhotos) return Conflict(new { error = "Add up to 4 photos." });
            foreach (var file in form.Photos)
            {
                if (await ServiceOptions.Photo(file, ct) is not { } image) return Conflict(new { error = "Use JPG, PNG or WebP photos of up to 10 MB each." });
                photos.Add(new RequestPhoto { Image = image });
            }
        }
        var packages = perItem ? 1 : (int)Math.Ceiling(form.Quantity / (double)(offer?.Terms.Unit is null ? Math.Max(1, provider.PricingQuantity) : 1));
        if (packages > 500) return Conflict(new { error = "Choose between 1 and 500 pricing units on the provider profile." });
        var tracking = IsClient && form.Tracking && await db.Projects.AnyAsync(x => x.Id == form.ProjectId && x.ClientUserId == UserId);
        // Guests do not hold a time. It is held when they sign in and send the request.
        if (IsClient)
            try { await workflow.HoldAsync(UserId, provider.Id, startsAt, form.DurationHours); }
            catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException) { return Conflict(new { error = error.Message }); }
        await team.Save(new TeamSelection
        {
            ProviderProfileId = provider.Id, OfferId = form.OfferId, ProjectId = tracking ? form.ProjectId : null,
            ScheduledFor = startsAt, DurationHours = form.DurationHours, Quantity = perItem ? 1 : form.Quantity, PackageCount = packages,
            DeliveryLocation = form.DeliveryLocation?.Trim(), DeliveryNotes = form.DeliveryNotes?.Trim(),
            Choices = choices.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(choices), Photos = photos
        });
        return Json(new
        {
            next = tracking ? Url.Action("Index", "Tracking", new { projectId = form.ProjectId, requestId = form.RequestId })
                : Url.Action("Index", "Marketplace", form.Route(), null, null, $"provider-{provider.Id}")
        });
    }
}
