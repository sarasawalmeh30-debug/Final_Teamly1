using System.Globalization;
using System.Text.RegularExpressions;

namespace TEAMLY.Web.Services;

/// <summary>Splits the signed text of an agreement into parts for display. The stored text never changes.</summary>
public sealed partial class AgreementText
{
    public sealed record Choice(string Label, string? Value, string? Price);
    public sealed record Piece(string Name, string Quantity);
    public sealed record Check(string Item, string Delivered, string Returned, string Damaged, string Missing, string Note);

    public string Project { get; private init; } = "";
    public string Provider { get; private init; } = "";
    public string Client { get; private init; } = "";
    public string Service { get; private init; } = "";
    public string Mode { get; private init; } = "";
    public string Location { get; private init; } = "";
    public string Notes { get; private init; } = "";
    public string When { get; private init; } = "";
    public string Price { get; private init; } = "";
    public string PriceNote { get; private init; } = "";
    public string Recorded { get; private init; } = "";
    public string Cash { get; private init; } = "";
    public string Remaining { get; private init; } = "";
    public string Compensation { get; private init; } = "";
    public bool Claimed { get; private init; }
    public bool ClaimPaid { get; private init; }
    public string Note { get; private init; } = "";
    public List<Choice> Choices { get; private init; } = [];
    public List<Piece> Pieces { get; private init; } = [];
    public List<string> Inspection { get; private init; } = [];

    /// <summary>Null when the text has another layout, so the page shows it as it was written.</summary>
    public static AgreementText? Read(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var when = Array.FindIndex(lines, line => WhenLine().IsMatch(line));
        if (when < 2) return null;
        var price = Array.FindIndex(lines, when, line => PriceLine().IsMatch(line));
        if (price < 0) return null;
        var claim = Array.FindIndex(lines, price, line => ClaimLine().IsMatch(line));
        if (claim < price + 2) return null;

        var people = lines[0].LastIndexOf(" / ", StringComparison.Ordinal);
        var project = people < 0 ? -1 : lines[0].LastIndexOf(" · ", people, StringComparison.Ordinal);
        var service = string.Join("\n", lines[1..when]).Split(" · ", 4);
        if (project < 0 || service.Length < 4) return null;

        var money = PriceLine().Match(lines[price]).Groups;
        var compensation = ClaimLine().Match(lines[claim]).Groups;
        var choices = string.Join("\n", lines[(when + 1)..price]);
        const string prefix = "Client choices: ";
        if (choices.StartsWith(prefix, StringComparison.Ordinal)) choices = choices[prefix.Length..];
        else if (choices.Length > 0) return null;

        return new AgreementText
        {
            Project = lines[0][..project], Provider = lines[0][(project + 3)..people], Client = lines[0][(people + 3)..],
            Service = service[0], Location = service[2], Notes = service[3].Trim(),
            Mode = service[1] switch { "ServiceOnly" => "Service only", "DeliveryOnly" => "Delivery", "DeliveryAndReturn" => "Delivery & return", var other => other },
            When = lines[when].Replace(" (Amman)", " Amman"),
            Price = Money(money[1].Value), PriceNote = money[2].Value, Recorded = Money(money[3].Value),
            Cash = Money(money[4].Value), Remaining = Money(money[5].Value),
            Choices = choices.Split("; ", StringSplitOptions.RemoveEmptyEntries).Select(ReadChoice).ToList(),
            Pieces = lines[price + 1].Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(ReadPiece).ToList(),
            Inspection = lines[(price + 2)..claim].Where(line => line.Trim().Length > 0).ToList(),
            Compensation = Money(compensation[1].Value), Claimed = compensation[1].Value.Any(c => c is >= '1' and <= '9'),
            ClaimPaid = compensation[2].Value == "True",
            Note = string.Join("\n", lines[(claim + 1)..]).Trim()
        };
    }

    /// <summary>The counts of one inspected item, or null for a fee line.</summary>
    public static Check? ReadCheck(string line)
    {
        var m = CheckLine().Match(line);
        return m.Success ? new(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value, m.Groups[5].Value, m.Groups[6].Value.Trim()) : null;
    }

    static Choice ReadChoice(string text)
    {
        var fee = ChoiceFee().Match(text);
        if (fee.Success) text = text[..fee.Index];
        var colon = text.IndexOf(": ", StringComparison.Ordinal);
        return new(colon < 0 ? text : text[..colon], colon < 0 ? null : text[(colon + 2)..], fee.Success ? fee.Groups[1].Value : null);
    }

    static Piece ReadPiece(string text)
    {
        var at = text.LastIndexOf(" × ", StringComparison.Ordinal);
        return at < 0 ? new(text, "") : new(text[..at], text[(at + 3)..]);
    }

    static string Money(string value) => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
        ? number.ToString("0.00", CultureInfo.InvariantCulture) + " JOD" : value + " JOD";

    [GeneratedRegex(@"^\d{2} \S+ \d{4} .+ — \d{2} \S+ \d{4} .+ \(Amman\)$")]
    private static partial Regex WhenLine();
    [GeneratedRegex(@"^Price (\S+) JOD \((.+)\) · recorded (\S+) · cash acknowledged on signature (\S+) · remaining (\S+)$")]
    private static partial Regex PriceLine();
    [GeneratedRegex(@"^Compensation (\S+) JOD · paid (True|False)$")]
    private static partial Regex ClaimLine();
    [GeneratedRegex(@" \((\+\S+ JOD)\)$")]
    private static partial Regex ChoiceFee();
    [GeneratedRegex(@"^(.+?) · delivered (\d+), returned (\d+), damaged (\d+), missing (\d+) · (.*)$")]
    private static partial Regex CheckLine();
}
