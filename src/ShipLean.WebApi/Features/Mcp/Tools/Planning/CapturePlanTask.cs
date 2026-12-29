using System.ComponentModel;
using System.Text.Json.Serialization;
using ShipLean.Core;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

// One task of a plan: the brief one agent works from, the model role it runs on and the context it should fit in.
public sealed record CapturePlanTask
{
    [JsonPropertyName("title"), Description("A short title.")]
    public string? Title { get; init; }

    [JsonPropertyName("brief"), Description("The task's own brief in Markdown: goal, what to read, what it owns, its tests.")]
    public string? Brief { get; init; }

    [JsonPropertyName("model"), Description("The model role the task runs on, as the planning guide names them.")]
    public string? Model { get; init; }

    [JsonPropertyName("context_k"), Description("The context the task should fit in, in thousands of tokens.")]
    public int? ContextK { get; init; }

    [JsonPropertyName("estimate"), Description("The same size written in tokens, as text such as \"60k\", not a number. Send this or context_k.")]
    public string? Estimate { get; init; }

    // The size in tokens, from whichever was sent; null when neither was. The shape rules refuse two that differ.
    public long? SizeTokens()
        => TokenFormat.TryParse(Estimate, out var estimate) && estimate is { } tokens ? tokens : ContextK * 1000L;

    [JsonPropertyName("points"), Description("Story points, when the team estimates tasks.")]
    public decimal? Points { get; init; }

    [JsonPropertyName("owned_files"), Description("The files the task changes, each by its path from the repository root. The preview refuses a task that owns a source file but not a spec that exists beside it. The list is only for that check: name the owned files in the brief too.")]
    public IReadOnlyList<string>? OwnedFiles { get; init; }
}
