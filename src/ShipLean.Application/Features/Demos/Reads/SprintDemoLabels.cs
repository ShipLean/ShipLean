using System.Globalization;

namespace ShipLean.Application.Features.Demos.Reads;

// The labels the Demo tab shows, made here so the client formats nothing.
internal static class SprintDemoLabels
{
    // SprintDemoDto.AnalyticsWarning: a Ready demo whose agent could not reach the analytics.
    public const string AnalyticsUnreadable = "This demo could not read the project's analytics, so it shows no measure results. Remake it once the analytics can be reached.";

    // "1:05", or "1:02:03" from one hour. Whole seconds, rounded down, as a player shows them.
    public static string Duration(decimal seconds)
    {
        var total = (long)Math.Floor(Math.Max(0m, seconds));
        var hours = total / 3600;
        var minutes = total % 3600 / 60;
        var rest = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{rest:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{rest:00}");
    }
}
