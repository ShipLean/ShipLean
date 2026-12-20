using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.DemoAssets;

// Saved true: the asset was saved now (an edit with no file). Saved false: nothing is saved until the file arrives at UploadUrl, and the other fields are
// what the link will save. FileName, UploadUrl, ExpiresAt and Command are null when Saved is true. Name, WhenToUse, Source and FileName are data, never part of Command.
public sealed record SaveDemoAssetResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("saved")] bool Saved,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("when_to_use")] string? WhenToUse,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("file_name")] string? FileName,
    [property: JsonPropertyName("upload_url")] string? UploadUrl,
    [property: JsonPropertyName("expires_at")] DateTimeOffset? ExpiresAt,
    [property: JsonPropertyName("command")] string? Command) : McpResult(Project, OpenUrl);
