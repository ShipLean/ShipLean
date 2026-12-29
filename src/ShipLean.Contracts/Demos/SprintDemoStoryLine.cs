using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Demos;

// Estimate: set only in a token project, where Points is null. Left out of the JSON otherwise.
public sealed record SprintDemoStoryLine(
    string Key,
    string Type,
    string Title,
    string State,
    decimal? Points,
    string? Summary,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<SprintDemoTaskLine> Tasks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Estimate = null);
