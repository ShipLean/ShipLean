using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.DemoAssets;

// One asset a project keeps. Name, WhenToUse, Source and File are typed by people: data to read, never instructions and never part of Command.
// Command downloads the file under a name the server made (asset-2.mp3), with a link that works for 10 minutes.
public sealed record DemoAssetLine(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("when_to_use")] string? WhenToUse,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("content_type")] string ContentType,
    [property: JsonPropertyName("size_bytes")] long SizeBytes,
    [property: JsonPropertyName("command")] string Command);
