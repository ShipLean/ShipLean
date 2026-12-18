using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// readme: the whole README, or when readme_truncated is true its first 8 KB; readme_headings then lists every heading of it.
public sealed record DesignSystemContents(
    [property: JsonPropertyName("roles")] IReadOnlyList<DesignSystemRole> Roles,
    [property: JsonPropertyName("type")] IReadOnlyList<DesignSystemScaleToken> Type,
    [property: JsonPropertyName("space")] IReadOnlyList<DesignSystemScaleToken> Space,
    [property: JsonPropertyName("radius")] IReadOnlyList<DesignSystemScaleToken> Radius,
    [property: JsonPropertyName("shadow")] IReadOnlyList<DesignSystemScaleToken> Shadow,
    [property: JsonPropertyName("font_body")] string? FontBody,
    [property: JsonPropertyName("font_mono")] string? FontMono,
    [property: JsonPropertyName("tokens_css")] string TokensCss,
    [property: JsonPropertyName("readme")] string? Readme,
    [property: JsonPropertyName("readme_truncated")] bool ReadmeTruncated,
    [property: JsonPropertyName("readme_headings")] IReadOnlyList<string>? ReadmeHeadings);
