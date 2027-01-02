using System.Text.Json;
using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Usage;

namespace ShipLean.WebApi.Features.WorkItems;

// Which of a Feature's fields a patch saved, as usage event names, read from the changes the write recorded. Clearing a
// field is not a save of it, and a measure rewritten with the same result does not save that result again.
public static class FeatureFieldUsage
{
    public static IReadOnlyList<string> EventsOf(IReadOnlyList<FieldChange> changes)
    {
        var events = new List<string>();
        if (changes.Any(change => change.Field == "goal" && TextOf(change.To) is not null))
        {
            events.Add(UsageEventNames.FeatureGoalSaved);
        }

        foreach (var measure in changes.Where(change => change.Field == "measure" && TextOf(change.To) is not null))
        {
            events.Add(UsageEventNames.FeatureMeasureSaved);
            if (ResultOf(measure.To) is { } result && result != ResultOf(measure.From))
            {
                events.Add(UsageEventNames.FeatureMeasureResultSaved);
            }
        }

        return events;
    }

    // A change holds the goal as its text and the measure as its one line (FeatureMeasureText). Null when there is none.
    private static string? TextOf(JsonElement value)
        => value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;

    private static string? ResultOf(JsonElement measure)
        => TextOf(measure) is { } line ? FeatureMeasureText.ResultIn(line) : null;
}
