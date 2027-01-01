using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// A file by its name and UTF-8 size.
internal sealed record PromptFileLine([property: JsonPropertyName("name")] string Name, [property: JsonPropertyName("bytes")] int Bytes);

// prompts with `prompt`: one prompt, the text of one version (TextOf: "v3" or "built-in"), the names of its files and the prompt's
// versions, newest first. With `file`, OpenedFile names it, Text is that file's text and TextOf says so
// ("notes.md of v1"). Update is there only when a newer built-in is waiting (status builtInUpdated).
internal sealed record PromptDetailResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("when_runs")] string WhenRuns,
    [property: JsonPropertyName("served_by")] string ServedBy,
    [property: JsonPropertyName("read_by")] string ReadBy,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("in_use_version")] int? InUseVersion,
    [property: JsonPropertyName("placeholders")] IReadOnlyList<string> Placeholders,
    [property: JsonPropertyName("inserted_parts")] IReadOnlyList<string> InsertedParts,
    [property: JsonPropertyName("text_of")] string TextOf,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("versions")] IReadOnlyList<PromptVersionLine> Versions,
    [property: JsonPropertyName("can_edit")] bool CanEdit,
    [property: JsonPropertyName("files")] IReadOnlyList<PromptFileLine> Files,
    [property: JsonPropertyName("opened_file")] string? OpenedFile,
    [property: JsonPropertyName("update"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PromptUpdateLine? Update) : McpResult(Project, OpenUrl);
