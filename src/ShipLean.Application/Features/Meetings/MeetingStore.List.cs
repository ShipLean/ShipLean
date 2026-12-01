using Dapper;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    public async Task<MeetingListDto> ListAsync(Guid projectId, MeetingFilter filter, CancellationToken cancellationToken = default)
    {
        var attendee = filter.Attendee?.Trim();
        var parameters = new
        {
            projectId,
            includeTranscript = false,
            from = filter.From?.ToUniversalTime(),
            to = filter.To?.ToUniversalTime(),
            attendeeId = Guid.TryParse(attendee, out var memberId) ? memberId : (Guid?)null,
            attendeeText = string.IsNullOrEmpty(attendee) ? null : attendee,
            unlinked = filter.Unlinked,
            externalId = ExternalIdOf(filter.ExternalId),
            words = (filter.Words ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        };
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<MeetingRow>(new CommandDefinition(ListSql, parameters, cancellationToken: cancellationToken));
        var total = await connection.QuerySingleAsync<int>(new CommandDefinition(CountSql, parameters, cancellationToken: cancellationToken));
        var textAttendees = await connection.QueryAsync<string>(new CommandDefinition(TextAttendeesSql, new { projectId, limit = TextAttendeeLimit }, cancellationToken: cancellationToken));
        var now = time.GetUtcNow();
        return new MeetingListDto([.. rows.Select(r => r.ToListItem(viewerZone, now))], total, [.. textAttendees]);
    }
}
