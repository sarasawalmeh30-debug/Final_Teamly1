using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[ApiController]
[Area("Provider")]
public sealed class ProvidersController(TeamlyDbContext db, UserManager<AppUser> users, IWebHostEnvironment environment) : ControllerBase
{
    private string UserId => users.GetUserId(User)!;

    private Task<ServiceCategory?> FindCategory(string name) => db.ServiceCategories
        .FirstOrDefaultAsync(x => x.Name == name || x.Slug == name);

    [HttpGet("/api/services")]
    public async Task<IActionResult> Services() => Ok((await db.ServiceCategories.AsNoTracking().Where(x => x.IsActive)
        .OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Slug, x.Description }).ToListAsync())
        .Select(x => new { x.Id, x.Name, x.Slug, x.Description, imageUrl = ServicePhotos.Url(environment.WebRootPath,x.Id,x.Slug) }));

    [HttpGet("/api/providers")]
    public async Task<IActionResult> Providers([FromQuery] string? service, [FromQuery] string? location, [FromQuery] string? search)
    {
        var q = db.ProviderProfiles.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(service)) q = q.Where(x => x.ServiceCategory.Contains(service) || (x.Category != null && x.Category.Name.Contains(service)));
        if (!string.IsNullOrWhiteSpace(location)) q = q.Where(x => x.Location.Contains(location));
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(x => x.DisplayBusinessName.Contains(search) || x.Description.Contains(search) || x.Location.Contains(search));
        var tiers = await ProviderPlans.Tiers(db);
        var rows = await q.OrderBy(x => x.DisplayBusinessName).Select(x => new
        {
            x.Id, x.UserId, Name = x.DisplayBusinessName, x.DisplayBusinessName, x.ProviderType,
            Service = !string.IsNullOrWhiteSpace(x.ServiceCategory) ? x.ServiceCategory : x.Category != null ? x.Category.Name : "", x.Location, x.Description,
            x.StartingPrice, x.PricingUnit, x.PricingQuantity, AverageRating = x.Reviews.Select(r => (double?)r.Rating).Average(),
            ReviewCount = x.Reviews.Count, Portfolio = x.Portfolio.Where(p => p.IsPublished).OrderBy(p => p.SortOrder)
                .Select(p => new { p.Id, p.Title, p.Description, p.AssetUrl })
        }).ToListAsync();
        // Business plans come first, then Professional, then Free. Names keep their order inside each plan.
        return Ok(rows.OrderByDescending(x => tiers.GetValueOrDefault(x.Id)).Select(x => new
        {
            x.Id, x.UserId, x.Name, x.DisplayBusinessName, x.ProviderType, x.Service, x.Location, x.Description,
            x.StartingPrice, x.PricingUnit, x.PricingQuantity, x.AverageRating, x.ReviewCount, x.Portfolio,
            PlanTier = tiers.GetValueOrDefault(x.Id)
        }));
    }

    [HttpGet("/api/providers/me/insights")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> Insights(CancellationToken ct)
    {
        var profile = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId)
            .Select(x => new { x.Id, Rating = x.Reviews.Select(r => (double?)r.Rating).Average(), Reviews = x.Reviews.Count }).SingleOrDefaultAsync(ct);
        if (profile is null) return NotFound(new { error = "Provider profile not found." });
        if (await ProviderPlans.Tier(db, profile.Id, ct) < 2)
            return StatusCode(403, new { error = "Performance insights are part of the Business plan." });
        var since = DateTime.UtcNow.AddDays(-30);
        var recent = await db.ProjectRequests.AsNoTracking().Where(r => r.ProviderProfileId == profile.Id && r.CreatedAt >= since)
            .Select(r => new { r.Status, r.CreatedAt, r.RespondedAt }).ToListAsync(ct);
        var closed = recent.Count(r => r.Status is RequestStatus.Accepted or RequestStatus.Rejected or RequestStatus.Expired);
        var replies = recent.Where(r => r.RespondedAt != null).Select(r => (r.RespondedAt!.Value - r.CreatedAt).TotalHours).ToList();
        var clients = await db.ProjectRequests.AsNoTracking().Where(r => r.ProviderProfileId == profile.Id && r.Status == RequestStatus.Accepted)
            .Select(r => new { r.Project.ClientUserId, r.ProjectId }).Distinct().ToListAsync(ct);
        return Ok(new
        {
            received = recent.Count,
            acceptanceRate = closed == 0 ? (int?)null : (int)Math.Round(100.0 * recent.Count(r => r.Status == RequestStatus.Accepted) / closed),
            replyHours = replies.Count == 0 ? (double?)null : Math.Round(replies.Average(), 1),
            returningClients = clients.GroupBy(c => c.ClientUserId).Count(g => g.Count() > 1),
            profile.Rating, profile.Reviews
        });
    }

    [HttpGet("/api/providers/me")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> MyProviderProfile() => Ok(await db.ProviderProfiles.AsNoTracking()
        .Where(x => x.UserId == UserId)
        .Select(x => new { x.Id, x.DisplayBusinessName, x.ProviderType, x.ServiceCategory, x.Location, x.Description, x.StartingPrice, x.PricingUnit, x.PricingQuantity, x.IsActive,
            Portfolio = x.Portfolio.Where(p => p.IsPublished).OrderBy(p => p.SortOrder).Select(p => new { p.Id, p.Title, p.Description, Url = p.AssetUrl, p.SortOrder }) })
        .SingleOrDefaultAsync());

    [HttpPut("/api/providers/me")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> SaveProvider(CreateProviderDto d)
    {
        var p = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId);
        if (p is null) return NotFound();
        var category = await FindCategory(d.ServiceCategory);
        p.DisplayBusinessName = d.DisplayBusinessName.Trim(); p.ServiceCategory = category?.Name ?? d.ServiceCategory.Trim();
        p.ServiceCategoryId = category?.Id; p.Location = d.Location.Trim(); p.Description = d.Description.Trim(); p.StartingPrice = d.StartingPrice;
        if (!string.IsNullOrWhiteSpace(d.PricingUnit)) p.PricingUnit = d.PricingUnit;
        if (d.PricingQuantity.HasValue) p.PricingQuantity = d.PricingQuantity.Value;
        await db.SaveChangesAsync();
        return Ok(new { p.Id, p.DisplayBusinessName, p.ServiceCategory, p.Location, p.Description, p.StartingPrice, p.PricingUnit, p.PricingQuantity });
    }

    [HttpGet("/api/providers/{id:int}")]
    public async Task<IActionResult> Provider(int id)
    {
        var tier = await ProviderPlans.Tier(db, id);
        return Ok(await db.ProviderProfiles.AsNoTracking()
        .Where(x => x.Id == id && x.IsActive)
        .Select(x => new { x.Id, Name = x.DisplayBusinessName, x.ProviderType,
            Service = !string.IsNullOrWhiteSpace(x.ServiceCategory) ? x.ServiceCategory : x.Category != null ? x.Category.Name : "", x.Location, x.Description, x.StartingPrice, x.PricingUnit, x.PricingQuantity,
            AverageRating = x.Reviews.Select(r => (double?)r.Rating).Average(), ReviewCount = x.Reviews.Count,
            Portfolio = x.Portfolio.Where(p => p.IsPublished).OrderBy(p => p.SortOrder)
                .Select(p => new { p.Id, p.Title, p.Description, p.AssetUrl, p.SortOrder }), PlanTier = tier })
        .SingleOrDefaultAsync());
    }

    [HttpGet("/api/providers/{id:int}/portfolio")]
    public async Task<IActionResult> Portfolio(int id) => Ok(await db.PortfolioItems.AsNoTracking()
        .Where(x => x.ProviderProfileId == id && x.Provider.IsActive && x.IsPublished).OrderBy(x => x.SortOrder)
        .Select(x => new { x.Id, x.Title, x.Description, x.AssetUrl, x.SortOrder }).ToListAsync());

    [HttpGet("/api/providers/{id:int}/availability")]
    public async Task<IActionResult> Availability(int id, [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var exists = await db.ProviderProfiles.AnyAsync(x => x.Id == id && x.IsActive);
        if (!exists) return NotFound();
        var start = from.ToUniversalTime(); var end = to.ToUniversalTime();
        if (end <= start || end - start > TimeSpan.FromDays(62)) return BadRequest(new { error = "Choose a valid availability date range." });
        var requestSlots = await db.ProjectRequests.AsNoTracking()
            .Where(x => x.ProviderProfileId == id && x.ScheduledFor != null && x.ScheduledFor.Value.AddHours(x.ScheduledDurationHours) > start && x.ScheduledFor < end
                && x.Status == RequestStatus.Accepted)
            .Select(x => new { scheduledFor = x.ScheduledFor!.Value, durationHours = x.ScheduledDurationHours, mine = false })
            .ToListAsync();
        var blocks = await db.ProviderBusyTimes.AsNoTracking()
            .Where(b => b.ProviderProfileId == id && b.StartUtc < end && b.StartUtc.AddHours(b.DurationHours) > start)
            .Select(b => new { scheduledFor = b.StartUtc, durationHours = b.DurationHours, mine = false }).ToListAsync();
        return Ok(requestSlots.Concat(blocks).Distinct().OrderBy(x => x.scheduledFor)
            .Select(x => new { scheduledFor = DateTime.SpecifyKind(x.scheduledFor, DateTimeKind.Utc), x.durationHours, x.mine }));
    }

    [HttpPost("/api/providers/{id:int}/reservations")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> ReserveSlot(int id, CreateSlotReservationDto d)
    {
        var providerExists = await db.ProviderProfiles.AnyAsync(x => x.Id == id && x.IsActive);
        if (!providerExists) return NotFound(new { error = "Provider not found." });
        var scheduled = d.ScheduledFor.ToUniversalTime(); var now = DateTime.UtcNow;
        if (scheduled <= now || d.DurationHours is < 1 or > 8760) return BadRequest(new { error = "Choose a future time and a valid duration." });
        var clientId = UserId;
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockProviderSchedule(id);
        var end = scheduled.AddHours(d.DurationHours);
        var requestBusy = await db.ProjectRequests.AnyAsync(x => x.ProviderProfileId == id
            && x.Status == RequestStatus.Accepted && x.ScheduledFor != null
            && x.ScheduledFor < end && x.ScheduledFor.Value.AddHours(x.ScheduledDurationHours) > scheduled);
        if (requestBusy || await db.ProviderBusyTimes.AnyAsync(b => b.ProviderProfileId == id && b.StartUtc < end && b.StartUtc.AddHours(b.DurationHours) > scheduled)) return Conflict(new { error = "This provider's time is already booked. Choose another time." });

        var priorHold = await db.ProviderSlotReservations.SingleOrDefaultAsync(x => x.ProviderProfileId == id
            && x.ClientUserId == clientId && x.ScheduledFor == scheduled && x.DurationHours == d.DurationHours
            && x.ProjectRequestId == null && x.ExpiresAt > now);
        if (priorHold is not null) return Ok(new { priorHold.Id, priorHold.ProviderProfileId, priorHold.ScheduledFor, priorHold.DurationHours, priorHold.ExpiresAt });

        var reservation = new ProviderSlotReservation
        {
            ProviderProfileId = id, ClientUserId = clientId, ScheduledFor = scheduled,
            DurationHours = d.DurationHours, CreatedAt = now, ExpiresAt = now.AddMinutes(30)
        };
        db.ProviderSlotReservations.Add(reservation);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { error = "This provider's time was just reserved by someone else. Choose another time." }); }
        await transaction.CommitAsync();
        return Ok(new { reservation.Id, reservation.ProviderProfileId, reservation.ScheduledFor, reservation.DurationHours, reservation.ExpiresAt });
    }

    [HttpPost("/api/providers/me/portfolio")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> AddPortfolioItem(CreatePortfolioItemDto d)
    {
        var provider = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId);
        if (provider is null) return NotFound();
        var item = new PortfolioItem { ProviderProfileId = provider.Id, Title = d.Title.Trim(), Description = d.Description.Trim(), AssetUrl = d.AssetUrl.Trim(), SortOrder = d.SortOrder };
        db.PortfolioItems.Add(item); await db.SaveChangesAsync();
        return Created($"/api/providers/{provider.Id}/portfolio", new { item.Id, item.Title, item.Description, item.AssetUrl, item.SortOrder });
    }

    [HttpPost("/api/providers/me/portfolio/upload")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    [RequestSizeLimit(75_000_000)]
    public async Task<IActionResult> UploadPortfolio([FromForm] List<IFormFile> files, CancellationToken cancellationToken)
    {
        var provider = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId, cancellationToken);
        if (provider is null) return NotFound();
        if (files.Count == 0) return BadRequest(new { error = "Choose at least one portfolio image or video." });
        if (files.Count > 12) return BadRequest(new { error = "Upload up to 12 portfolio files at a time." });
        if (files.Sum(file => file.Length) > 70_000_000) return BadRequest(new { error = "Portfolio files must total 70 MB or less." });

        var directory = Path.Combine(environment.WebRootPath, "uploads", "portfolio", provider.Id.ToString());
        Directory.CreateDirectory(directory);
        var saved = new List<(string Path, PortfolioItem Item)>();
        try
        {
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var isImage = extension is ".jpg" or ".jpeg" or ".png" or ".webp";
                var isVideo = extension is ".mp4" or ".mov" or ".webm";
                var expectedTypes = extension switch
                {
                    ".jpg" or ".jpeg" => new[] { "image/jpeg" },
                    ".png" => new[] { "image/png" },
                    ".webp" => new[] { "image/webp" },
                    ".mp4" => new[] { "video/mp4" },
                    ".mov" => new[] { "video/quicktime" },
                    ".webm" => new[] { "video/webm" },
                    _ => Array.Empty<string>()
                };
                var sizeLimit = isImage ? 10 * 1024 * 1024 : 50 * 1024 * 1024;
                var contentTypeMatches = expectedTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase)
                    || extension == ".mp4" && string.Equals(file.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase);
                if ((!isImage && !isVideo) || file.Length == 0 || file.Length > sizeLimit || !contentTypeMatches)
                {
                    foreach (var createdFile in saved) if (System.IO.File.Exists(createdFile.Path)) System.IO.File.Delete(createdFile.Path);
                    var reason = file.Length > sizeLimit
                        ? $"{Path.GetFileName(file.FileName)} exceeds the limit ({(isImage ? 10 : 50)} MB)."
                        : $"{Path.GetFileName(file.FileName)} has an unsupported file type. Choose JPG, PNG, WEBP, MP4, MOV, or WEBM.";
                    return BadRequest(new { error = reason });
                }

                var storedName = $"{Guid.NewGuid():N}{extension}";
                var diskPath = Path.Combine(directory, storedName);
                await using (var stream = new FileStream(diskPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    await file.CopyToAsync(stream, cancellationToken);
                var item = new PortfolioItem
                {
                    ProviderProfileId = provider.Id,
                    Title = Path.GetFileNameWithoutExtension(file.FileName)[..Math.Min(Path.GetFileNameWithoutExtension(file.FileName).Length, 160)],
                    AssetUrl = $"/uploads/portfolio/{provider.Id}/{storedName}",
                    SortOrder = await db.PortfolioItems.CountAsync(x => x.ProviderProfileId == provider.Id, cancellationToken)
                };
                saved.Add((diskPath, item));
            }
            db.PortfolioItems.AddRange(saved.Select(x => x.Item));
            await db.SaveChangesAsync(cancellationToken);
            return Ok(saved.Select(x => new { x.Item.Id, x.Item.Title, x.Item.AssetUrl, x.Item.SortOrder }));
        }
        catch
        {
            foreach (var file in saved) if (System.IO.File.Exists(file.Path)) System.IO.File.Delete(file.Path);
            throw;
        }
    }

    [HttpDelete("/api/providers/me/portfolio/{id:int}")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> DeletePortfolioItem(int id)
    {
        var item = await db.PortfolioItems.SingleOrDefaultAsync(x => x.Id == id && x.Provider.UserId == UserId);
        if (item is null) return NotFound();
        var uploadedPath = item.AssetUrl.StartsWith("/uploads/portfolio/", StringComparison.Ordinal)
            ? Path.GetFullPath(Path.Combine(environment.WebRootPath, item.AssetUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)))
            : null;
        var webRoot = Path.GetFullPath(environment.WebRootPath) + Path.DirectorySeparatorChar;
        db.PortfolioItems.Remove(item); await db.SaveChangesAsync();
        if (uploadedPath is not null && uploadedPath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(uploadedPath))
            System.IO.File.Delete(uploadedPath);
        return NoContent();
    }

    [HttpGet("/api/reviews/me")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> MyReviewableProjects() => Ok(await db.ProjectRequests.AsNoTracking()
        .Where(x => x.Project.ClientUserId == UserId && x.Status == RequestStatus.Accepted)
        .OrderByDescending(x => x.Project.UpdatedAt)
        .Select(x => new
        {
            projectId = x.ProjectId,
            projectName = x.Project.Name,
            projectStatus = x.Project.Status.ToString(),
            eventDate = x.Project.EventDate,
            providerProfileId = x.ProviderProfileId,
            providerName = x.Provider.DisplayBusinessName,
            service = x.Provider.Category != null ? x.Provider.Category.Name : x.Provider.ServiceCategory,
            review = db.Reviews.Where(r => r.ProjectId == x.ProjectId && r.ProviderProfileId == x.ProviderProfileId)
                .Select(r => new { r.Id, r.Rating, r.Comment, r.CreatedAt }).FirstOrDefault()
        }).ToListAsync());

    [HttpPost("/api/reviews")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> AddReview(CreateReviewDto d)
    {
        var project = await db.Projects.SingleOrDefaultAsync(x => x.Id == d.ProjectId && x.ClientUserId == UserId && x.Status == ProjectStatus.Completed);
        if (project is null) return NotFound(new { error = "Only your completed projects can be reviewed." });
        var accepted = await db.ProjectRequests.AnyAsync(x => x.ProjectId == d.ProjectId && x.ProviderProfileId == d.ProviderProfileId && x.Status == RequestStatus.Accepted);
        if (!accepted) return Forbid();
        if (await db.Reviews.AnyAsync(x => x.ProjectId == d.ProjectId && x.ProviderProfileId == d.ProviderProfileId)) return Conflict(new { error = "This project has already been reviewed." });
        var review = new Review { ProjectId = d.ProjectId, ProviderProfileId = d.ProviderProfileId, ReviewerUserId = UserId, Rating = d.Rating, Comment = d.Comment.Trim() };
        db.Reviews.Add(review); await db.SaveChangesAsync(); return Created($"/api/providers/{d.ProviderProfileId}/reviews", new { review.Id, review.Rating, review.Comment, review.CreatedAt });
    }

    [HttpGet("/api/providers/{id:int}/reviews")]
    public async Task<IActionResult> Reviews(int id) => Ok(await db.Reviews.AsNoTracking().Where(x => x.ProviderProfileId == id)
        .OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.Rating, x.Comment, Reviewer = x.Reviewer.DisplayName, x.CreatedAt }).ToListAsync());
}
