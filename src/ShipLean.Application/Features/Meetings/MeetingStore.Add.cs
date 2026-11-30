using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.Core;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    // TODO: store the work item, the meeting row and its attendees in one transaction and return the stored meeting; for now this answers the final shape without writing.
    public async Task<AddMeetingResultDto> AddAsync(Guid projectId, AddMeetingRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw ApiException.Validation("A meeting needs a title.", "title");
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectKey = await connection.QuerySingleAsync<string>(new CommandDefinition("SELECT key FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken));
        var matches = await matcher.MatchAsync(projectId, request.Attendees ?? [], cancellationToken);
        var key = $"{projectKey}-0";
        var attendees = matches.Select((m, i) => new MeetingAttendeeDto(i + 1, m.Name, m.MemberId, m.MemberName)).ToList();
        var meeting = new MeetingDto(
            key, request.Title.Trim(), request.StartedAt, DisplayDate.DayTime(request.StartedAt, viewerZone.Zone), request.DurationMinutes, request.Source, request.Summary,
            null, !string.IsNullOrEmpty(request.Transcript), null, null, attendees, 0, 0, 1, $"/p/{projectKey}/meetings/{key}");
        return new AddMeetingResultDto(meeting, matches);
    }
}
