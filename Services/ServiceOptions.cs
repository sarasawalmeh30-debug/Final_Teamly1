using System.Text.Json;
using SkiaSharp;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>
/// What clients can choose before they send a request. Each provider switches on only what they really offer,
/// and the answers travel with the request so the provider sees them before accepting.
/// </summary>
public static class ServiceOptions
{
    public const int MaxPhotos = 4;

    private static ServiceOption Number(string label) => new(label, ServiceOption.Number);
    private static ServiceOption Text(string label) => new(label, ServiceOption.Text);
    private static ServiceOption Extra(string label) => new(label, ServiceOption.Extra);
    private static ServiceOption Pick(string label, params string[] choices) => new(label, ServiceOption.Choice, 0, choices.Select(x => new OptionChoice(x)).ToArray());
    private static readonly ServiceOption Photos = new("Photos of the style you like", ServiceOption.Photos);

    /// <summary>Suggestions shown to a provider for each service. Providers can also add their own.</summary>
    public static readonly Dictionary<string, ServiceOption[]> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Decoration"] =
        [
            Number("Chairs"), Number("Guest tables"), Number("Flower arrangements"), Number("Balloon bunches"),
            Extra("Stage decoration"), Extra("Entrance decoration"), Extra("Decorative lighting"), Extra("Photo corner"), Extra("Name or welcome sign"),
            Text("Colours and theme"), Photos
        ],
        ["Venues & Halls"] =
        [
            Pick("Hall", "Regular hall", "Diamond hall"),
            Extra("Drums before the entrance"), Extra("Drums during the party"), Extra("Hospitality"), Extra("Children's room"), Extra("Phone covering service"), Extra("Bridal room"), Extra("Sound system"), Extra("Parking service"),
            Text("Seating and timing requests")
        ],
        ["Photography"] =
        [
            Number("Edited photos"), Number("Printed photos"), Number("Enlarged photos"),
            Extra("Printed album"), Extra("Framed photo"), Extra("Second photographer"), Extra("Drone photos"), Extra("All original photos"),
            Text("Moments you want photographed"), Photos
        ],
        ["Videography"] =
        [
            Extra("Short highlight"), Extra("Full event video"), Extra("Drone filming"), Extra("Camera crane"), Extra("Live screen in the hall"), Extra("Original footage"),
            Text("Moments you want filmed")
        ],
        ["Video Editing"] =
        [
            Number("Finished videos"),
            Extra("Subtitles"), Extra("Music and sound effects"), Extra("Colour correction"), Extra("Fast delivery"),
            Text("Editing style and links to examples")
        ],
        ["Catering"] =
        [
            Number("Meals"), Number("Children's meals"), Number("Giveaway pieces"),
            Extra("Cake"), Extra("Sweets table"), Extra("Fruit table"), Extra("Coffee and hot drinks"), Extra("Cold drinks"), Extra("Serving staff"),
            Text("Menu, allergies and food requests")
        ],
        ["Music & DJ"] =
        [
            Extra("Drums for the entrance"), Extra("Live singer"), Extra("Sound system"), Extra("Party lighting"), Extra("Wireless microphones"),
            Text("Songs to play or avoid")
        ],
        ["Special Effects"] =
        [
            Extra("Cold sparklers"), Extra("Low fog"), Extra("Confetti"), Extra("Coloured smoke"), Extra("Laser show"), Extra("Bubbles"),
            Text("When you want each effect")
        ],
        ["Favors & Gifts"] =
        [
            Number("Pieces"),
            Extra("Printed names"), Extra("Thank-you card"), Extra("Gift wrapping"),
            Text("Colours and text to print"), Photos
        ],
        ["Event Staff"] =
        [
            Number("Reception hosts"), Number("Waiters"), Number("Security"), Number("Cleaning"),
            Extra("Matching uniform"),
            Text("Tasks and dress code")
        ],
        ["Event Planners"] =
        [
            Extra("Full planning"), Extra("Event day only"), Extra("Invitations"), Extra("Guest list and replies"), Extra("Rehearsal"),
            Text("Colours and theme"), Photos
        ]
    };

    private static readonly ServiceOption[] General = [Text("What do you need?"), Photos];

    public static ServiceOption[] Suggested(string service) => Catalog.GetValueOrDefault(service) ?? General;

    /// <summary>The catalog as the provider's terms editor reads it. The empty name is for services added later.</summary>
    public static string Json => JsonSerializer.Serialize(Catalog.Append(new("", General)).ToDictionary(x => x.Key, x => x.Value));

    /// <summary>
    /// The options a client can fill in. Providers only list what they sell and its price. The number of guests,
    /// the client's wishes and style photos are asked here for every provider of the service.
    /// </summary>
    public static ServiceOption[] For(Terms terms)
    {
        var questions = Suggested(terms.Service).Where(x => x.Kind is ServiceOption.Text or ServiceOption.Photos);
        // Terms saved before this feature have no list, so only unpriced quantities are asked.
        var offered = terms.Options ?? Suggested(terms.Service).Where(x => x.Kind == ServiceOption.Number).ToArray();
        if (AsksGuests(terms.Service)) questions = questions.Prepend(Number(Guests));
        var asked = questions.Where(x => !offered.Any(o => o.Label == x.Label || o.Kind == ServiceOption.Photos && x.Kind == ServiceOption.Photos)).ToList();
        return [.. asked.Where(x => x.Label == Guests), .. offered, .. asked.Where(x => x.Label != Guests)];
    }

    public const string Guests = "Guests";
    private static bool AsksGuests(string service) => !Catalog.ContainsKey(service)
        || service is "Decoration" or "Venues & Halls" or "Catering" or "Event Staff" or "Event Planners";

    /// <summary>Checks the client's answers, given by option position. Prices always come from the provider's terms.</summary>
    public static bool TryRead(Terms terms, string? json, out List<ClientChoice> choices)
    {
        choices = [];
        if (string.IsNullOrWhiteSpace(json)) return true;
        Dictionary<int, string?>? answers;
        try { answers = JsonSerializer.Deserialize<Dictionary<int, string?>>(json); }
        catch (JsonException) { return false; }
        var options = For(terms);
        foreach (var (index, raw) in (answers ?? []).OrderBy(x => x.Key))
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value)) continue;
            if (index < 0 || index >= options.Length) return false;
            var option = options[index];
            decimal price = 0;
            switch (option.Kind)
            {
                case ServiceOption.Number:
                    if (!int.TryParse(value, out var count) || count is < 1 or > 100000 || option.Label == Guests && count > terms.Capacity) return false;
                    price = option.Price * count; value = count.ToString();
                    break;
                case ServiceOption.Extra:
                    if (value != "true") return false;
                    price = option.Price; value = "Yes";
                    break;
                case ServiceOption.Choice:
                    if (option.Choices?.FirstOrDefault(x => x.Label == value) is not { } picked) return false;
                    price = picked.Price;
                    break;
                case ServiceOption.Text:
                    if (value.Length > 1000) return false;
                    break;
                default: return false;
            }
            choices.Add(new(option.Label, option.Kind, value, price));
        }
        return choices.Sum(x => x.Price) <= 100000000;
    }

    public static List<ClientChoice> Parse(string? json) => string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<ClientChoice>>(json)!;
    public static decimal Extras(string? json) => Parse(json).Sum(x => x.Price);

    /// <summary>One line for signed documents and the assistant.</summary>
    public static string Line(string? json) => string.Join("; ", Parse(json).Select(x =>
        (x.Kind == ServiceOption.Extra ? x.Label : $"{x.Label}: {x.Value}") + (x.Price > 0 ? $" (+{x.Price:0.##} JOD)" : "")));

    /// <summary>Reads a client's picture, turns it upright and keeps a size that is enough to see the style. Null when it is not a usable image.</summary>
    public static async Task<byte[]?> Photo(IFormFile file, CancellationToken ct)
    {
        if (file.Length is 0 or > 10_000_000) return null;
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        using var codec = SKCodec.Create(new MemoryStream(stream.ToArray()));
        if (codec is null || codec.Info.Width * (long)codec.Info.Height > 50_000_000
            || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)) return null;
        using var source = SKBitmap.Decode(stream.ToArray());
        if (source is null) return null;
        var turn = codec.EncodedOrigin switch { SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.LeftBottom => 270, _ => 0 };
        var scale = Math.Min(1f, 1600f / Math.Max(source.Width, source.Height));
        int width = Math.Max(1, (int)(source.Width * scale)), height = Math.Max(1, (int)(source.Height * scale));
        using var target = turn % 180 == 0 ? new SKBitmap(width, height) : new SKBitmap(height, width);
        using (var canvas = new SKCanvas(target))
        using (var picture = SKImage.FromBitmap(source))
        {
            canvas.Clear(SKColors.White);
            canvas.Translate(target.Width / 2f, target.Height / 2f);
            canvas.RotateDegrees(turn);
            canvas.DrawImage(picture, new SKRect(-width / 2f, -height / 2f, width / 2f, height / 2f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var data = target.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }
}
