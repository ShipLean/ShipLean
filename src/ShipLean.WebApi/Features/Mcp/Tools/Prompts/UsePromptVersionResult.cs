using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// The prompt after use_prompt_version or keep_prompt: its status and the custom version now in use (null for the built-in).
internal sealed record UsePromptVersionResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("in_use_version")] int? InUseVersion) : McpResult(Project, OpenUrl);
