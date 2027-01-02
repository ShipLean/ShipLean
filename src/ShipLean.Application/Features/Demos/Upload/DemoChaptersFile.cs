using System.Text.Json;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Upload;

// K8's chapters part: the rules a chapters.json must meet, as a pure parse. The checks that need the database are the upload's: that each key
// is a live item, and that a Feature demo lists its own Feature. The keys of the features and of the chapters
// come back trimmed and upper-cased.
public static class DemoChaptersFile
{
    public const int MaxBytes = 1024 * 1024;
    public const int MaxChapters = 200;
    public const int MaxTitleLength = 200;
    public const int MaxReasonLength = 300;
    public const string Part = "chapters";

    private const string FeaturesShape =
        "\"features\": [{\"key\": \"SHIP-101\", \"screensChanged\": true, \"screens\": 2, \"clips\": 2, \"pictures\": 0}, "
        + "{\"key\": \"SHIP-102\", \"screensChanged\": true, \"screens\": 1, \"clips\": 0, \"pictures\": 1, \"noClipsReason\": \"The phone app can't run here.\"}]";

    // All that an agent with an older prompt needs to fix its video.
    private const string EveryScreenIsSeen =
        "Every new or changed screen must be seen in the video, and a card, a diagram or text doesn't count. "
        + "Show each one with the first of these that works: a clip of the screen working with its data in it, a screenshot of the running local copy, "
        + "the repository's own screenshot of that screen, such as a test baseline (git ls-files '*-snapshots/*.png'), or the Feature's mock-up, tagged \"Mock-up\", or else one made from the screen's own code. "
        + "If the video leaves a screen out, put it in the video first: changing the numbers alone doesn't show it. Then send it again with the same link.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static DemoChaptersJson Parse(ReadOnlySpan<byte> json)
    {
        DemoChaptersJson? file;
        try
        {
            file = JsonSerializer.Deserialize<DemoChaptersJson>(json, Options);
        }
        catch (JsonException)
        {
            throw Invalid($"The chapters part must be JSON like {{\"durationSeconds\": 142.6, \"chapters\": [{{\"title\": \"Intro\", \"startSeconds\": 0}}], {FeaturesShape}}}.");
        }

        if (file is null || file.Chapters is null)
        {
            throw Invalid("The chapters part must hold durationSeconds and a chapters list.");
        }

        if (file.DurationSeconds <= 0)
        {
            throw Invalid("The chapters' durationSeconds must be above 0.");
        }

        if (file.Chapters.Count is 0 or > MaxChapters)
        {
            throw Invalid($"The chapters part must hold 1 to {MaxChapters} chapters.");
        }

        if (file.Analytics is { } analytics && !DemoAnalytics.Reported.Contains(analytics))
        {
            throw Invalid("The chapters' analytics must be \"read\", \"unreachable\" or \"notSetUp\".");
        }

        for (var i = 0; i < file.Chapters.Count; i++)
        {
            Check(file, i);
        }

        return file with
        {
            Chapters = [.. file.Chapters.Select(c => c.FeatureKey is { } key ? c with { FeatureKey = KeyOf(key) } : c)],
            Features = FeaturesOf(file),
        };
    }

    // A refusal of the features list. It shows the shape, so an agent with an older prompt can fix its file and send it again.
    public static ApiException FeaturesRefused(string problem)
        => Invalid($"{problem} chapters.json needs one entry for each Feature the video has a chapter about, like {FeaturesShape}.");

    private static IReadOnlyList<DemoFeatureScreensJson> FeaturesOf(DemoChaptersJson file)
    {
        if (file.Features is not { } listed)
        {
            throw FeaturesRefused("The chapters part has no features list.");
        }

        List<DemoFeatureScreensJson> features = [.. listed.Select((entry, index) => Checked(entry, index + 1))];
        if (features.GroupBy(f => f.Key).FirstOrDefault(same => same.Count() > 1) is { } repeated)
        {
            throw FeaturesRefused($"The features list has {repeated.Key} twice.");
        }

        var keys = features.Select(f => f.Key).ToHashSet();
        return file.Chapters.Select(c => c.FeatureKey).OfType<string>().Select(KeyOf).FirstOrDefault(key => !keys.Contains(key)) is { } unlisted
            ? throw FeaturesRefused($"A chapter names {unlisted}, which has no entry in the features list.")
            : features;
    }

    private static DemoFeatureScreensJson Checked(DemoFeatureScreensJson? entry, int number)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.Key))
        {
            throw FeaturesRefused($"Entry {number} of the features list has no key.");
        }

        var key = KeyOf(entry.Key);
        if (entry.ScreensChanged is not { } screensChanged)
        {
            throw FeaturesRefused($"{key}'s entry in the features list doesn't say screensChanged: whether the Feature changed a screen.");
        }

        if (entry.Clips is not { } clips)
        {
            throw FeaturesRefused($"{key}'s entry in the features list doesn't say clips: how many of its new or changed screens a recording in the video shows working.");
        }

        if (clips < 0)
        {
            throw FeaturesRefused($"{key}'s clips can't be below 0.");
        }

        var reason = string.IsNullOrWhiteSpace(entry.NoClipsReason) ? null : entry.NoClipsReason.Trim();
        if (reason is not null && (reason.Length > MaxReasonLength || reason.Any(char.IsControl)))
        {
            throw FeaturesRefused($"{key}'s noClipsReason must be one line of at most {MaxReasonLength} characters.");
        }

        if (entry.Screens < 0 || entry.Pictures < 0)
        {
            throw FeaturesRefused($"{key}'s {(entry.Screens < 0 ? "screens" : "pictures")} can't be below 0.");
        }

        if (screensChanged)
        {
            CheckEveryScreenIsSeen(key, entry.Screens, clips, entry.Pictures);
        }
        else if (entry.Screens > 0)
        {
            throw FeaturesRefused($"{key} says screensChanged false but has {Count(entry.Screens.Value, "screen")}. With a new or changed screen, screensChanged is true.");
        }

        return screensChanged && clips == 0 && reason is null
            ? throw FeaturesRefused($"{key} changed a screen but the video has 0 clips of it, so its entry needs a noClipsReason.")
            : new DemoFeatureScreensJson(key, screensChanged, entry.Screens, clips, entry.Pictures, reason);
    }

    private static void CheckEveryScreenIsSeen(string key, int? screens, int clips, int? pictures)
    {
        if (screens is null || pictures is null)
        {
            var noScreens = screens is null ? "no screens (how many new or changed screens the Feature has)" : null;
            var noPictures = pictures is null ? "no pictures (how many of its screens a still picture shows)" : null;
            var missing = string.Join(" and ", new[] { noScreens, noPictures }.OfType<string>());
            throw FeaturesRefused($"{key} changed a screen, and its entry has {Count(clips, "clip")} but {missing}. {EveryScreenIsSeen}");
        }

        if (screens == 0)
        {
            throw FeaturesRefused($"{key} says screensChanged true but 0 screens. Count each new or changed screen of the Feature. {EveryScreenIsSeen}");
        }

        if ((long)clips + pictures.Value < screens)
        {
            throw FeaturesRefused(
                $"{key} has {Count(screens.Value, "new or changed screen")}, but the video shows only {clips + pictures.Value}: {clips} in a recording (clips) and {pictures.Value} in a picture (pictures). One recording of 3 screens counts 3 clips. {EveryScreenIsSeen}");
        }
    }

    private static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number} {thing}s";

    private static string KeyOf(string key) => key.Trim().ToUpperInvariant();

    private static void Check(DemoChaptersJson file, int index)
    {
        var chapter = file.Chapters[index];
        var number = index + 1;
        if (chapter is null || string.IsNullOrWhiteSpace(chapter.Title) || chapter.Title.Length > MaxTitleLength)
        {
            throw Invalid($"Chapter {number} needs a title of 1 to {MaxTitleLength} characters.");
        }

        if (chapter.Title.Any(char.IsControl))
        {
            throw Invalid($"Chapter {number}'s title holds a control character.");
        }

        if (chapter.FeatureKey is { } key && string.IsNullOrWhiteSpace(key))
        {
            throw Invalid($"Chapter {number}'s featureKey is blank.");
        }

        if (index == 0 && chapter.StartSeconds != 0)
        {
            throw Invalid("The first chapter must start at 0.");
        }

        if (index > 0 && chapter.StartSeconds <= file.Chapters[index - 1].StartSeconds)
        {
            throw Invalid($"Chapter {number} must start after chapter {index}.");
        }

        if (chapter.StartSeconds >= file.DurationSeconds)
        {
            throw Invalid($"Chapter {number} must start before the video ends ({file.DurationSeconds} seconds).");
        }
    }

    private static ApiException Invalid(string message) => ApiException.Validation(message, Part);
}
