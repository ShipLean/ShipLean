using System.Text.Json;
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
        if (changes.Any(change => change.Field == "goal" && change.To.ValueKind == JsonValueKind.String && change.To.GetString() != ""))
        {
            events.Add(UsageEventNames.FeatureGoalSaved);
        }

        foreach (var measure in changes.Where(change => change.Field == "measure" && change.To.ValueKind == JsonValueKind.Object))
        {
            events.Add(UsageEventNames.FeatureMeasureSaved);
            if (ResultOf(measure.To) is { } result && result != ResultOf(measure.From))
            {
                events.Add(UsageEventNames.FeatureMeasureResultSaved);
            }
        }

        return events;
    }

    // The result's JSON text, or null when the measure has none.
    private static string? ResultOf(JsonElement measure)
        => measure.ValueKind == JsonValueKind.Object && measure.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
            ? result.GetRawText()
            : null;
}
