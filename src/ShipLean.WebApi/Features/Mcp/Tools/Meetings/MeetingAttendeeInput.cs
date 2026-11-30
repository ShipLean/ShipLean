using System.Text.Json.Serialization;
using ShipLean.Contracts.Meetings;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// An attendee change as the tool takes it: the attendee at `position` becomes the member, or plain text when member_id is null.
public sealed record MeetingAttendeeInput(
    [property: JsonPropertyName("position")] int Position,
    [property: JsonPropertyName("member_id")] Guid? MemberId)
{
    public MeetingAttendeeChange ToChange() => new(Position, MemberId);
}
