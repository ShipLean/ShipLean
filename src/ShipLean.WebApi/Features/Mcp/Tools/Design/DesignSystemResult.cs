using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// status: noRepository, notRead, unreadable, noManifest, broken, ok or stale. Only an answer with a reading has name, tier and files.
// stale: the newest commit gave no reading, so this is the last good one. unreachable: the repository can't be reached now, so this is the last good reading.
// contents is set for another repository, no repository given, or contents true.
public sealed record DesignSystemResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("message")] string? Message,
    [property: JsonPropertyName("source")] DesignSystemSource? Source = null,
    [property: JsonPropertyName("setup_prompt")] string? SetupPrompt = null,
    [property: JsonPropertyName("stale")] bool? Stale = null,
    [property: JsonPropertyName("unreachable")] bool? Unreachable = null,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("tier")] int? Tier = null,
    [property: JsonPropertyName("tier_label")] string? TierLabel = null,
    [property: JsonPropertyName("headline")] string? Headline = null,
    [property: JsonPropertyName("files")] IReadOnlyList<DesignSystemFile>? Files = null,
    [property: JsonPropertyName("failing_checks")] IReadOnlyList<DesignSystemFailingCheck>? FailingChecks = null,
    [property: JsonPropertyName("contents")] DesignSystemContents? Contents = null) : McpResult(Project, OpenUrl);
