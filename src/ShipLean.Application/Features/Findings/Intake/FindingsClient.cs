using System.Text.RegularExpressions;

namespace ShipLean.Application.Features.Findings.Intake;

// What a web batch's headers say about the browser (K3). Only these few words are stored, never a header as it came.
internal sealed partial record FindingsClient(string? Browser, string? Os, string? Device, string? Language)
{
    public static FindingsClient None { get; } = new(null, null, null, null);

    public static FindingsClient From(string? userAgent, string? acceptLanguage)
        => string.IsNullOrWhiteSpace(userAgent)
            ? None with { Language = LanguageFrom(acceptLanguage) }
            : new FindingsClient(BrowserFrom(userAgent), OsFrom(userAgent), DeviceFrom(userAgent), LanguageFrom(acceptLanguage));

    private static bool Has(string userAgent, params string[] marks) => marks.Any(mark => userAgent.Contains(mark, StringComparison.Ordinal));

    // Order matters: most browsers also name Chrome and Safari.
    private static string BrowserFrom(string userAgent)
    {
        if (Has(userAgent, "Edg/", "EdgA/", "EdgiOS/", "Edge/"))
        {
            return "Edge";
        }

        if (Has(userAgent, "OPR/", "SamsungBrowser/"))
        {
            return "Other";
        }

        if (Has(userAgent, "Firefox/", "FxiOS/"))
        {
            return "Firefox";
        }

        if (Has(userAgent, "Chrome/", "CriOS/"))
        {
            return "Chrome";
        }

        return Has(userAgent, "Safari/") && Has(userAgent, "Version/") ? "Safari" : "Other";
    }

    // An iPhone says "like Mac OS X" and an Android phone says "Linux", so those two are asked first.
    private static string OsFrom(string userAgent)
    {
        if (Has(userAgent, "iPhone", "iPad", "iPod"))
        {
            return "iOS";
        }

        if (Has(userAgent, "Android"))
        {
            return "Android";
        }

        if (Has(userAgent, "Windows"))
        {
            return "Windows";
        }

        if (Has(userAgent, "Macintosh", "Mac OS X"))
        {
            return "macOS";
        }

        return Has(userAgent, "Linux") ? "Linux" : "Other";
    }

    private static string DeviceFrom(string userAgent)
    {
        if (Has(userAgent, "iPad", "Tablet") || (Has(userAgent, "Android") && !Has(userAgent, "Mobi")))
        {
            return "tablet";
        }

        return Has(userAgent, "iPhone", "iPod", "Mobi") ? "phone" : "desktop";
    }

    // The first tag of Accept-Language when it looks like one, in its usual casing: en, en-AU, zh-Hant.
    private static string? LanguageFrom(string? acceptLanguage)
    {
        var first = acceptLanguage?.Split(',')[0].Split(';')[0].Trim();
        var tag = first is null ? null : LanguageTag().Match(first);
        if (tag is not { Success: true })
        {
            return null;
        }

        var script = tag.Groups["script"].Value;
        var region = tag.Groups["region"].Value;
        return string.Concat(
            tag.Groups["language"].Value.ToLowerInvariant(),
            script.Length == 0 ? string.Empty : $"-{char.ToUpperInvariant(script[0])}{script[1..].ToLowerInvariant()}",
            region.Length == 0 ? string.Empty : $"-{region.ToUpperInvariant()}");
    }

    [GeneratedRegex(
        @"^(?<language>[A-Za-z]{2,3})(-(?<script>[A-Za-z]{4}))?(-(?<region>[A-Za-z]{2}|[0-9]{3}))?\z",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LanguageTag();
}
