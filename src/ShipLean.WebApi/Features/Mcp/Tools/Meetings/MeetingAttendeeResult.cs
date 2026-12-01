using System.Text.Json.Serialization;
using ShipLean.Contracts.Meetings;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// member is the project member's display name, or null when the attendee is plain text.
public sealed record MeetingAttendeeResult(
    [property: JsonPropertyName("position")] int Position,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("member")] string? Member)
{
    public static MeetingAttendeeResult From(MeetingAttendeeDto attendee) => new(attendee.Position, attendee.Name, attendee.MemberName);
}
