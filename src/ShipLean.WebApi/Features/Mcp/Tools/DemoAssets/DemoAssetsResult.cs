using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.DemoAssets;

// ExpiresAt is null when the project has no asset to link. NotListed counts the assets past the first 100.
public sealed record DemoAssetsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("expires_at")] DateTimeOffset? ExpiresAt,
    [property: JsonPropertyName("assets")] IReadOnlyList<DemoAssetLine> Assets,
    [property: JsonPropertyName("not_listed")] int NotListed) : McpResult(Project, OpenUrl);
