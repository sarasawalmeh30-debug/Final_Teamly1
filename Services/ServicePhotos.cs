using SkiaSharp;

namespace TEAMLY.Web.Services;

public static class ServicePhotos
{
    public static string PathFor(string root, int id) => Path.Combine(root, "uploads", "services", $"{id}.webp");

    public static string? Url(string root, int id, string slug)
    {
        var photo = new FileInfo(PathFor(root, id));
        if (photo.Exists) return $"/uploads/services/{id}.webp?v={photo.LastWriteTimeUtc.Ticks}";
        var image = slug switch
        {
            "photography" => "photography2", "videography" => "videography", "event-staff" => "staff",
            "event-planners" => "planner", "favors-gifts" => "Gifts", "decoration" => "Decoration",
            "catering" => "Catering", "music-dj" => "DJ_music", "video-editing" => "video_edit",
            "venues-halls" => "Halls", "special-effects" => "effect", _ => null
        };
        return image == null ? null : $"/img/{image}.jpeg";
    }

    public static async Task<byte[]?> Prepare(IFormFile file)
    {
        if (file.Length is <= 0 or > 5 * 1024 * 1024) return null;
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec == null || (long)codec.Info.Width * codec.Info.Height > 20000000 ||
            codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)) return null;
        using var bitmap = SKBitmap.Decode(bytes);
        if (bitmap == null) return null;
        var scale = Math.Min(1d, 1200d / Math.Max(bitmap.Width, bitmap.Height));
        using var scaled = bitmap.Resize(new SKImageInfo(Math.Max(1,(int)(bitmap.Width*scale)), Math.Max(1,(int)(bitmap.Height*scale))), new SKSamplingOptions(SKFilterMode.Linear));
        using var data = scaled?.Encode(SKEncodedImageFormat.Webp, 85);
        return data?.ToArray();
    }
}
