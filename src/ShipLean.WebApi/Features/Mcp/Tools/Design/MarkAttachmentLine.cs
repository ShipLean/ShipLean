using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// screen_mockup is the file's mark after the call, null when the name was refused (error says why).
public sealed record MarkAttachmentLine(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("screen_mockup")] bool? ScreenMockup,
    [property: JsonPropertyName("error")] string? Error);
