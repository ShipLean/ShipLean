using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignSystemSource(
    [property: JsonPropertyName("repo")] string Repo,
    [property: JsonPropertyName("branch")] string Branch,
    [property: JsonPropertyName("sha")] string? Sha,
    [property: JsonPropertyName("committed")] string? Committed,
    [property: JsonPropertyName("read")] string? Read);
