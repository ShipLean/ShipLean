using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;
using ShipLean.Core;

namespace ShipLean.Application.Features.Meetings;

public sealed class MeetingLinks(NpgsqlDataSource dataSource, IViewerZone viewerZone) : IMeetingLinks
{
    private const string Sql = """
        SELECT w.key, w.title, m.started_at AS StartedAt, m.summary
        FROM meeting m
        JOIN work_item w ON w.id = m.work_item_id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.project_id = (SELECT a.project_id FROM work_item a WHERE a.id = @workItemId)
          AND EXISTS (
            SELECT 1 FROM work_item_link l
            WHERE l.archived_at IS NULL AND l.link_type = 'related'
              AND ((l.source_id = @workItemId AND l.target_id = w.id) OR (l.target_id = @workItemId AND l.source_id = w.id)))
        ORDER BY m.started_at DESC, w.number DESC
        """;

    public async Task<IReadOnlyList<LinkedMeetingDto>> LinkedToAsync(Guid workItemId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<LinkedRow>(new CommandDefinition(Sql, new { workItemId }, cancellationToken: cancellationToken));
        return [.. rows.Select(r => new LinkedMeetingDto(r.Key, r.Title, r.StartedAt, DisplayDate.DayTime(r.StartedAt, viewerZone.Zone), r.Summary))];
    }

    private sealed record LinkedRow(string Key, string Title, DateTimeOffset StartedAt, string? Summary);
}
