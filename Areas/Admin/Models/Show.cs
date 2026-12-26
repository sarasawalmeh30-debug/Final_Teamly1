using System.Globalization;

namespace TEAMLY.Web.Areas.Admin.Models;

/// <summary>Dates and amountsas the admin pages show them. Stored times are UTC and shown in Amman time.</summary>
public static class Show
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    public static string Date(DateTime? value) => value is DateTime d ? d.AddHours(3).ToString("d MMM yyyy", English) : "Not available";
    public static string Stamp(DateTime? value) => value is DateTime d ? d.AddHours(3).ToString("MMM d, yyyy, h:mm tt", English) : "Not available";
    public static string Number(decimal value) => value.ToString("#,##0.##", English);
    public static string Money(decimal value) => value.ToString("#,##0.00", English) + " JOD";
    public static string Label(string value) => value.Length == 0 ? "Unknown" : char.ToUpperInvariant(value[0]) + value[1..];
    public static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => part[0])).ToUpperInvariant();
    public static string Or(string? value, string fallback = "Not available") => string.IsNullOrWhiteSpace(value) ? fallback : value;
}
