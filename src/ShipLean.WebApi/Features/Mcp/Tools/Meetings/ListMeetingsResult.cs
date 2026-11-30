using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

public sealed record ListMeetingsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("meetings")] IReadOnlyList<MeetingListEntry> Meetings) : McpResult(Project, OpenUrl);
