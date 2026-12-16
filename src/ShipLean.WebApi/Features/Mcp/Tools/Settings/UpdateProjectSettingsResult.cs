using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// applied false: a preview, nothing written (Plan and ExpiresInMinutes are set; pass `plan` back with the same arguments to apply).
// applied true: what was saved. Notes are what else the change does.
internal sealed record UpdateProjectSettingsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("section")] string Section,
    [property: JsonPropertyName("changes")] IReadOnlyList<SettingChangeLine> Changes,
    [property: JsonPropertyName("notes")] IReadOnlyList<string> Notes,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes) : McpResult(Project, OpenUrl);
