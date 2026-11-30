using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

public sealed record AddMeetingResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("matched_attendees")] IReadOnlyList<string> MatchedAttendees,
    [property: JsonPropertyName("unmatched_attendees")] IReadOnlyList<string> UnmatchedAttendees) : McpResult(Project, OpenUrl);
