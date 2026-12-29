using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

// Category is the state's category (proposed, inProgress, resolved, completed, removed). StartedAt and FinishedAt are UTC: StartedAt is the
// first move into progress, null until then; FinishedAt is the last move into Completed, null unless the task is Completed now. EstimateK is the task's size in thousands of tokens. The Actual fields and Compactions come from
// its reports (the largest measured one, else the largest guess); every one is null where unknown. ReviewRounds counts its review comments; Orphan is set when the task's report left it behind.
public sealed record PlanStatusTask(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("assignee")] string? Assignee,
    [property: JsonPropertyName("model")] string? Model,
    [property: JsonPropertyName("context_k")] int? ContextK,
    [property: JsonPropertyName("started_at")] DateTimeOffset? StartedAt,
    [property: JsonPropertyName("finished_at")] DateTimeOffset? FinishedAt,
    [property: JsonPropertyName("commits")] IReadOnlyList<PlanCommit> Commits,
    [property: JsonPropertyName("review_rounds")] int ReviewRounds,
    [property: JsonPropertyName("orphan")] bool Orphan,
    [property: JsonPropertyName("estimate_k")] int? EstimateK,
    [property: JsonPropertyName("actual_k")] int? ActualK,
    [property: JsonPropertyName("actual_start_k")] int? ActualStartK,
    [property: JsonPropertyName("actual_measured")] bool? ActualMeasured,
    [property: JsonPropertyName("compactions")] int? Compactions,
    [property: JsonPropertyName("actual_over_estimate")] decimal? ActualOverEstimate);
