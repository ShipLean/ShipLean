using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// prompt_file: one file of a prompt version. Bytes is the stored size, the one the "## Files" list shows; Text is filtered for the agent.
internal sealed record PromptFileResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("prompt")] string Prompt,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("bytes")] int Bytes,
    [property: JsonPropertyName("text")] string Text) : McpResult(Project, OpenUrl);
