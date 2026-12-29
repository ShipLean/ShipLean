using ShipLean.Application.Plans;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Core;

namespace ShipLean.Application.Features.Demos.Data;

// SHIP-2330: how long a Feature's plan took, taken from its timeline rather than worked out again. Waves come from the plan's
// stories (key and wave label, in key order): tagged waves in wave order, then each untagged story as a wave of its own. A wave's
// times are its stories' brackets on the timeline. Every list is capped; Cut says whether a cap dropped anything.
internal static class DemoTiming
{
    internal const int MaxWaves = SprintDemoDataReader.MaxStoriesPerFeature;
    internal const int MaxStoryKeysPerWave = SprintDemoDataReader.MaxStoriesPerFeature;
    internal const string StillOpen = "still open";

    public static (SprintDemoTiming Timing, bool Cut) Build(FeatureTimelineViewDto timeline, IReadOnlyList<(string Key, WaveLabel? Wave)> planStories)
    {
        var stories = timeline.Stories.ToDictionary(story => story.Key, StringComparer.Ordinal);
        var groups = planStories.Where(story => story.Wave is not null)
            .GroupBy(story => story.Wave!)
            .OrderBy(group => group.Key)
            .Select(group => (Label: (string?)group.Key.Text, Keys: group.Select(story => story.Key).ToList()))
            .Concat(planStories.Where(story => story.Wave is null).Select(story => (Label: (string?)null, Keys: new List<string> { story.Key })))
            .ToList();
        var cut = groups.Count > MaxWaves || groups.Any(group => group.Keys.Count > MaxStoryKeysPerWave);
        var waves = groups.Take(MaxWaves).Select(group => Wave(group.Label, group.Keys, stories)).ToList();

        var execution = new SprintDemoExecution(timeline.Execution.Start, timeline.Execution.End, timeline.Execution.CalendarDays, timeline.Execution.Split);
        return (new SprintDemoTiming(execution, waves, timeline.Links.Ui), cut);
    }

    private static SprintDemoWave Wave(string? label, List<string> keys, Dictionary<string, TimelineStoryDto> stories)
    {
        var brackets = keys.Select(key => stories.GetValueOrDefault(key)).ToList();
        var starts = brackets.Select(story => story?.Start).OfType<DateTimeOffset>().ToList();
        DateTimeOffset? start = starts.Count == 0 ? null : starts.Min();
        DateTimeOffset? end = brackets.All(story => story?.End is not null) ? brackets.Max(story => story!.End) : null;
        // A length up to now would read as a delay, so a started wave with no end only says that it is open.
        double? hours = start is { } from && end is { } to ? Math.Round((to - from).TotalHours, 1, MidpointRounding.AwayFromZero) : null;
        var open = start is null ? null : StillOpen;
        var duration = hours is { } h ? DisplayDate.Duration(h) : open;
        return new SprintDemoWave(label, [.. keys.Take(MaxStoryKeysPerWave)], start, end, hours, duration);
    }
}
