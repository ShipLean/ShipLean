using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Rituals;

// applied false: a preview, nothing written, Id null. NextRuns is what the schedule gives, also for a ritual that is saved switched off.
internal sealed record CreateRitualResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("id")] Guid? Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("schedule")] string Schedule,
    [property: JsonPropertyName("cron")] string Cron,
    [property: JsonPropertyName("zone")] string Zone,
    [property: JsonPropertyName("next_runs")] IReadOnlyList<RitualNextRunLine> NextRuns,
    [property: JsonPropertyName("agent_connection")] string? AgentConnection,
    [property: JsonPropertyName("notes")] IReadOnlyList<string> Notes,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes) : McpResult(Project, OpenUrl);
