using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>
/// Keeps the providers a visitor picked in the database. A guest can pick providers first and sign in later:
/// the guest rows then move to the client's account.
/// </summary>
public sealed class ClientTeam(TeamlyDbContext db, IHttpContextAccessor accessor)
{
    private const string GuestCookie = "TEAMLY.Guest";
    private HttpContext Context => accessor.HttpContext!;

    /// <summary>The key that owns the rows. A guest gets a cookie only when something has to be saved.</summary>
    private async Task<string?> Owner(bool create = false)
    {
        var guest = Guid.TryParseExact(Context.Request.Cookies[GuestCookie], "N", out var id) ? $"guest:{id:N}" : null;
        if (Context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } user)
        {
            if (guest is not null && Context.User.IsInRole("Client")) await Adopt(guest, user);
            return user;
        }
        if (guest is not null || !create) return guest;
        id = Guid.NewGuid();
        Context.Response.Cookies.Append(GuestCookie, id.ToString("N"), new CookieOptions
        {
            HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax, Secure = Context.Request.IsHttps, MaxAge = TimeSpan.FromDays(7)
        });
        return $"guest:{id:N}";
    }

    private async Task Adopt(string guest, string user)
    {
        var picked = await db.TeamSelections.Where(x => x.OwnerKey == guest).ToListAsync();
        if (picked.Count > 0)
        {
            var providers = picked.Select(x => x.ProviderProfileId).ToList();
            db.TeamSelections.RemoveRange(await db.TeamSelections
                .Where(x => x.OwnerKey == user && x.ProjectId == null && providers.Contains(x.ProviderProfileId)).ToListAsync());
            foreach (var row in picked) row.OwnerKey = user;
            await db.SaveChangesAsync();
        }
        Context.Response.Cookies.Delete(GuestCookie);
    }

    /// <summary>The team being built, or the replacement picked for one existing project.</summary>
    public async Task<List<TeamSelection>> Selections(int? projectId = null)
    {
        if (await Owner() is not { } owner) return [];
        return await db.TeamSelections.Include(x => x.Provider).Include(x => x.Offer!).ThenInclude(x => x.ServiceCategory)
            .Where(x => x.OwnerKey == owner && x.ProjectId == projectId && x.Provider.IsActive).OrderBy(x => x.Id).ToListAsync();
    }

    /// <summary>Saves a choice. Picking the same provider again replaces the earlier time.</summary>
    public async Task Save(TeamSelection choice)
    {
        var owner = (await Owner(create: true))!;
        // A project waits for one replacement at a time. A new team can hold many providers.
        db.TeamSelections.RemoveRange(await db.TeamSelections.Where(x => x.OwnerKey == owner && x.ProjectId == choice.ProjectId
            && (choice.ProjectId != null || x.ProviderProfileId == choice.ProviderProfileId)).ToListAsync());
        choice.OwnerKey = owner; choice.UpdatedAt = DateTime.UtcNow;
        db.TeamSelections.Add(choice);
        await db.SaveChangesAsync();
    }

    public async Task Remove(int providerId)
    {
        if (await Owner() is not { } owner) return;
        await db.TeamSelections.Where(x => x.OwnerKey == owner && x.ProjectId == null && x.ProviderProfileId == providerId).ExecuteDeleteAsync();
    }

    public async Task<TeamDraft?> Draft() => await Owner() is { } owner
        ? await db.TeamDrafts.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerKey == owner) : null;

    public async Task SaveDraft(string? name, int? projectId)
    {
        var owner = (await Owner(create: true))!;
        var draft = await db.TeamDrafts.SingleOrDefaultAsync(x => x.OwnerKey == owner);
        if (draft is null) db.TeamDrafts.Add(draft = new TeamDraft { OwnerKey = owner });
        if (!string.IsNullOrWhiteSpace(name)) draft.ProjectName = name.Trim();
        draft.ProjectId = projectId; draft.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task ClearDraft()
    {
        if (await Owner() is { } owner) await db.TeamDrafts.Where(x => x.OwnerKey == owner).ExecuteDeleteAsync();
    }

    /// <summary>Guest rows are no use after the guest cookie ends.</summary>
    public static async Task RemoveOldGuests(TeamlyDbContext db, CancellationToken ct)
    {
        var limit = DateTime.UtcNow.AddDays(-7);
        await db.TeamSelections.Where(x => x.OwnerKey.StartsWith("guest:") && x.UpdatedAt < limit).ExecuteDeleteAsync(ct);
        await db.TeamDrafts.Where(x => x.OwnerKey.StartsWith("guest:") && x.UpdatedAt < limit).ExecuteDeleteAsync(ct);
    }

    /// <summary>The agreed terms set the price. Providers without published terms use their listed rate.</summary>
    public static decimal? Price(TeamSelection x)
    {
        if (x.Offer is not null) return x.Offer.Terms.Total(x.PackageCount) + ServiceOptions.Extras(x.Choices);
        return x.Provider.StartingPrice is not { } rate ? null
            : x.Provider.PricingUnit == "hour" ? rate * x.Quantity / Math.Max(1, x.Provider.PricingQuantity) : rate * x.PackageCount;
    }

    public static string Service(TeamSelection x) => x.Offer?.ServiceCategory.Name ?? x.Provider.ServiceCategory;
}
