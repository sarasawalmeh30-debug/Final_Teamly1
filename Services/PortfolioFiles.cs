using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Checks and stores a provider's portfolio images and videos.</summary>
public sealed class PortfolioFiles(TeamlyDbContext db, IWebHostEnvironment environment)
{
    public const long RequestLimit = 75_000_000;

    /// <summary>Returns the reason when a file cannot be used, or null when all of them can.</summary>
    public static string? Refuse(IReadOnlyCollection<IFormFile> files)
    {
        if (files.Count > 12) return "Upload up to 12 portfolio files at a time.";
        if (files.Sum(file => file.Length) > 70_000_000) return "Portfolio files must total 70 MB or less.";
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName);
            string[] types = Path.GetExtension(name).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => ["image/jpeg"], ".png" => ["image/png"], ".webp" => ["image/webp"],
                ".mp4" => ["video/mp4", "application/octet-stream"], ".mov" => ["video/quicktime"], ".webm" => ["video/webm"], _ => []
            };
            var megabytes = types.Any(type => type.StartsWith("image/")) ? 10 : 50;
            if (types.Length > 0 && file.Length > megabytes * 1024L * 1024) return $"{name} exceeds the limit ({megabytes} MB).";
            if (file.Length == 0 || !types.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
                return $"{name} has an unsupported file type. Choose JPG, PNG, WEBP, MP4, MOV, or WEBM.";
        }
        return null;
    }

    /// <summary>Saves files that passed <see cref="Refuse"/>. Nothing is kept when one of them fails.</summary>
    public async Task<List<PortfolioItem>> Save(int providerId, IReadOnlyCollection<IFormFile> files, CancellationToken ct)
    {
        var directory = Path.Combine(environment.WebRootPath, "uploads", "portfolio", providerId.ToString());
        Directory.CreateDirectory(directory);
        var next = await db.PortfolioItems.Where(x => x.ProviderProfileId == providerId).MaxAsync(x => (int?)x.SortOrder, ct) + 1 ?? 0;
        var written = new List<string>();
        var items = new List<PortfolioItem>();
        try
        {
            foreach (var file in files)
            {
                var stored = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
                written.Add(Path.Combine(directory, stored));
                await using (var stream = new FileStream(written[^1], FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    await file.CopyToAsync(stream, ct);
                var title = Path.GetFileNameWithoutExtension(file.FileName);
                items.Add(new PortfolioItem
                {
                    ProviderProfileId = providerId, Title = title[..Math.Min(title.Length, 160)],
                    AssetUrl = $"/uploads/portfolio/{providerId}/{stored}", SortOrder = next++
                });
            }
            db.PortfolioItems.AddRange(items);
            await db.SaveChangesAsync(ct);
            return items;
        }
        catch
        {
            foreach (var path in written) File.Delete(path);
            throw;
        }
    }

    /// <summary>Removes items of this provider, with the files that were uploaded for them.</summary>
    public async Task Remove(int providerId, IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        var items = await db.PortfolioItems.Where(x => x.ProviderProfileId == providerId && ids.Contains(x.Id)).ToListAsync(ct);
        db.PortfolioItems.RemoveRange(items);
        await db.SaveChangesAsync(ct);
        var folder = $"/uploads/portfolio/{providerId}/";
        foreach (var item in items.Where(x => x.AssetUrl.StartsWith(folder)))
        {
            // Only a plain file name inside this provider's own folder.
            var path = Path.Combine(environment.WebRootPath, "uploads", "portfolio", providerId.ToString(), Path.GetFileName(item.AssetUrl));
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
