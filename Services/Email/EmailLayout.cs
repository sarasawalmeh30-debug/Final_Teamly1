using System.Net;
using System.Text.RegularExpressions;

namespace TEAMLY.Web.Services;

/// <summary>The one design every TEAMLY email shares: the site's popup, built from tables and inline styles so mail apps keep it.</summary>
public static partial class EmailLayout
{
    /// <summary>The popup's ribbon and roses: the id used in the email, and the file in wwwroot/img.</summary>
    public static readonly (string Id, string File)[] Pictures =
        [("teamly-bow@teamly", "teamly-email-bow.jpg"), ("teamly-roses@teamly", "teamly-email-roses.jpg")];

    public static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
    public static string Lines(string? value) => E(value).ReplaceLineEndings("<br>");
    public static bool IsArabic(string? value) => value is not null && ArabicLetter().IsMatch(value);

    public static string Page(bool rtl, string label, string title, string content, string? footer = null)
    {
        var (side, way, font) = rtl ? ("right", "rtl", "Tahoma,Arial,sans-serif") : ("left", "ltr", "Georgia,'Times New Roman',serif");
        return $"""
            <!doctype html><html lang="{(rtl ? "ar" : "en")}" dir="{way}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0;padding:0;background:#dbe6d8">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#dbe6d8"><tr><td align="center" style="padding:28px 10px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#ffffff" style="max-width:600px;border:1px solid #cddccb;border-radius:20px;overflow:hidden">
            <tr><td style="border-bottom:1px solid #d9e4d8">
              <table role="presentation" dir="ltr" width="100%" cellpadding="0" cellspacing="0"><tr>
                <td width="124" valign="top"><img src="cid:{Pictures[0].Id}" width="124" height="86" alt="TEAMLY" style="display:block;border:0;background:#23483a;color:#f1f7ee;font:bold 17px/86px Georgia,serif;text-align:center"></td>
                <td align="{side}" dir="{way}" valign="middle" style="padding:14px 22px 14px 14px;font-family:Tahoma,Arial,sans-serif;overflow-wrap:anywhere">
                  <p style="margin:0 0 3px;color:#6b7c70;font-size:12px;font-weight:bold">TEAMLY · {E(label)}</p>
                  <h1 dir="auto" style="margin:0;color:#355e3b;font:bold 22px/1.35 {font}">{E(title)}</h1></td>
              </tr></table>
            </td></tr>
            <tr><td align="{side}" dir="{way}" style="padding:24px 24px 6px;color:#253329;font:16px/1.75 Tahoma,Arial,sans-serif;overflow-wrap:anywhere">
            {content}
            </td></tr>
            <tr><td align="center" style="padding:20px 24px 12px;color:#5d6b61;font:13px/1.7 Tahoma,Arial,sans-serif">{footer ?? (rtl ? "كل ما يحتاجه مشروعك في مكان واحد" : "Everything you need, one team.")}</td></tr>
            <tr><td bgcolor="#23483a" style="height:16px;font-size:0;line-height:0"><img src="cid:{Pictures[1].Id}" width="600" alt="" style="display:block;width:100%;height:auto;border:0"></td></tr>
            </table></td></tr></table></body></html>
            """;
    }

    public static string Text(string? value) => $"""<p dir="auto" style="margin:0 0 16px">{Lines(value)}</p>""";

    public static string Button(string url, string text) => $"""
        <table role="presentation" cellpadding="0" cellspacing="0" style="margin-top:24px"><tr><td bgcolor="#355e3b" style="border-radius:11px">
        <a href="{E(url)}" style="display:inline-block;padding:12px 28px;color:#ffffff;font:bold 15px/1.5 Tahoma,Arial,sans-serif;text-decoration:none">{E(text)}</a></td></tr></table>
        """;

    public static string Panel(string label, string? value) => $"""
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin-top:18px"><tr><td bgcolor="#eaf4e9" style="padding:14px 18px;border:1px solid #d0e2cd;border-radius:12px">
        <div style="color:#55695a;font-size:13px">{E(label)}</div><div dir="auto" style="margin-top:2px">{Lines(value)}</div></td></tr></table>
        """;

    /// <summary>Label and value pairs. Empty values are left out.</summary>
    public static string Rows(params (string Label, string? Value)[] rows) =>
        """<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin-top:6px">""" +
        string.Concat(rows.Where(x => !string.IsNullOrWhiteSpace(x.Value)).Select(x => $"""
            <tr><td valign="top" width="34%" style="padding:9px 0;border-top:1px solid #e0e9df;color:#55695a;font-size:14px">{E(x.Label)}</td>
            <td valign="top" dir="auto" style="padding:9px 0 9px 10px;border-top:1px solid #e0e9df;font-size:15px"><strong>{Lines(x.Value)}</strong></td></tr>
            """)) + "</table>";

    /// <summary>The same email as plain text, for apps that do not show HTML.</summary>
    public static string PlainText(string html)
    {
        var text = Hidden().Replace(html, "");
        text = Link().Replace(text, m => m.Groups[1].Value.StartsWith("mailto:") ? m.Groups[2].Value : $"{m.Groups[2].Value}: {m.Groups[1].Value}");
        text = LineEnd().Replace(WhiteSpace().Replace(text, " "), "\n");
        text = WebUtility.HtmlDecode(Tag().Replace(text, " "));
        return string.Join("\n", text.Split('\n').Select(x => WhiteSpace().Replace(x, " ").Trim()).Where(x => x.Length > 0));
    }

    [GeneratedRegex(@"[\u0600-\u06FF]")] private static partial Regex ArabicLetter();
    [GeneratedRegex(@"<head>.*?</head>", RegexOptions.Singleline)] private static partial Regex Hidden();
    [GeneratedRegex(@"<a [^>]*href=""([^""]*)""[^>]*>(.*?)</a>", RegexOptions.Singleline)] private static partial Regex Link();
    [GeneratedRegex(@"<br>|</(p|h1|div|tr)>")] private static partial Regex LineEnd();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex Tag();
    [GeneratedRegex(@"\s+")] private static partial Regex WhiteSpace();
}
