using System.Globalization;
using System.Text.RegularExpressions;

namespace TEAMLY.Web.Areas.Client.Models;

/// <summary>Dates and amounts as the client pages show them. Stored times are UTC and shown in Amman time.</summary>
public static partial class Show
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    public static DateTime Local(DateTime utc) => utc.AddHours(3);
    public static string Day(DateTime utc) => Local(utc).ToString("d MMM yyyy", English);
    public static string LongDay(DateTime utc) => Local(utc).ToString("d MMMM yyyy", English);
    public static string IsoDay(DateTime utc) => Local(utc).ToString("yyyy-MM-dd", English);
    public static string Time(DateTime utc) => Local(utc).ToString("h:mm tt", English);
    public static string Stamp(DateTime utc) => Local(utc).ToString("MMM d, yyyy, h:mm tt", English);
    public static string Number(decimal value) => value.ToString("#,##0.##", English);
    public static string Plain(decimal value) => value.ToString("0.##", English);
    public static string Rating(double? value) => value is > 0 ? value.Value.ToString("0.0", English) : "New";
    /// <summary>First letters of the first two words.</summary>
    public static string Initials(string name)
    {
        var letters = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(First));
        return letters.Length > 0 ? letters.ToUpperInvariant() : "P";
    }
    /// <summary>First letter only, for the small provider circles.</summary>
    public static string Initial(string name) => name.Trim() is { Length: > 0 } text ? First(text).ToUpperInvariant() : "P";
    /// <summary>A price covers a quantity of a unit, such as "1 hour" or "50 photos".</summary>
    public static string Unit(string? unit, int quantity)
    {
        var name = unit switch { "hour" => "hour", "photo" => "photo", "video" => "finished video", "favor" => "favor", "item" => "item", "package" => "package", _ => "service" };
        return $"{quantity} {name}{(quantity == 1 ? "" : "s")}";
    }
    public static bool IsVideo(string? url) => VideoFile().IsMatch(url ?? "");
    private static string First(string word) => StringInfo.GetNextTextElement(word);
    [GeneratedRegex(@"\.(mp4|mov|webm)(?:$|[?#])", RegexOptions.IgnoreCase)] private static partial Regex VideoFile();
}
