using System.ComponentModel;
using System.Text.Json.Serialization;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.WebApi.Features.Mcp.Tools;

// A Feature's measure as an agent sends it. Every part may be left out here; FeatureFieldRules.CheckMeasure, which the store
// calls, says which ones are missing.
public sealed record MeasureInput
{
    [JsonPropertyName("what"), Description("What is counted, in one line of at most 300 characters, such as \"Checkouts finished in two taps\".")]
    public string? What { get; init; }

    [JsonPropertyName("today"), Description("Where it stands today, with its period, such as \"0 a week\". At most 200 characters.")]
    public string? Today { get; init; }

    [JsonPropertyName("target"), Description("The number to reach, with its period, such as \"50 a week\". Decide it now: \"to confirm\", \"tbc\" and \"unknown\" are refused in every part. At most 200 characters.")]
    public string? Target { get; init; }

    [JsonPropertyName("by"), Description("By when the target is reached, such as \"30 Nov 2026\". At most 200 characters.")]
    public string? By { get; init; }

    [JsonPropertyName("source"), Description("Where the number comes from, such as \"the checkout analytics dashboard\". At most 200 characters.")]
    public string? Source { get; init; }

    [JsonPropertyName("result"), Description("What it came to. Leave out until someone has looked.")]
    public MeasureResultInput? Result { get; init; }

    // A patch writes the measure whole, so the parts left out come from the stored one. With nothing stored they stay empty, which
    // CheckMeasure refuses.
    public FeatureMeasure Over(FeatureMeasure? stored)
    {
        var measure = new FeatureMeasure(
            What ?? stored?.What ?? "",
            Today ?? stored?.Today ?? "",
            Target ?? stored?.Target ?? "",
            By ?? stored?.By ?? "",
            Source ?? stored?.Source ?? "",
            Result?.Over(stored?.Result) ?? stored?.Result);

        // The stored verdict was about the old target, so a new one never keeps it.
        var sameGoal = measure.What.Trim() == stored?.What && measure.Target.Trim() == stored.Target;
        return sameGoal || measure.Result is null ? measure : measure with { Result = measure.Result with { Met = Result?.Met } };
    }
}
