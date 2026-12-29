using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

public sealed record RetroAnalysisDelayInput
{
    [JsonPropertyName("feature"), Description("The key of the Feature the delay is in.")]
    public required string Feature { get; init; }

    [JsonPropertyName("kind"), Description("waitingForMerge, betweenTasks or blocked.")]
    public required string Kind { get; init; }

    [JsonPropertyName("cause_ref"), Description("A short slug for the cause, the same each time it is the same cause. Needed with cause.")]
    public string? CauseRef { get; init; }

    [JsonPropertyName("cause"), Description("Why it waited. Leave out when the evidence doesn't show why.")]
    public string? Cause { get; init; }

    [JsonPropertyName("evidence"), Description("What shows the cause. Needed with cause.")]
    public string? Evidence { get; init; }

    [JsonPropertyName("proposed_change"), Description("What to change so it doesn't happen again. Needed with cause.")]
    public string? ProposedChange { get; init; }

    [JsonPropertyName("action"), Description("The key of an action item for the cause.")]
    public string? Action { get; init; }
}
