using System.Globalization;

namespace ShipLean.Application.Features.Demos.Reads;

// The labels the Demo tab shows, made here so the client formats nothing.
internal static class SprintDemoLabels
{
    // SprintDemoDto.AnalyticsWarning: a Ready demo whose agent could not reach the analytics.
    public const string AnalyticsUnreadable = "This demo could not read the project's analytics, so it shows no measure results. Remake it once the analytics can be reached.";

    // The notice of a demo that arrived without its own picture.
    public const string NoThumbnail = "This demo came without a thumbnail.";

    // The notice over the Features whose changed screens the demo shows without a recording, one line each.
    public static string PicturesOnly(int features) => features == 1 ? "1 Feature is shown in pictures only, not filmed:" : $"{features} Features are shown in pictures only, not filmed:";

    // The notice over the Features whose changed screens the demo doesn't show, one line each.
    public static string ScreensLeftOut(int features) => $"This demo leaves out the screens of {features} {(features == 1 ? "Feature" : "Features")}:";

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
