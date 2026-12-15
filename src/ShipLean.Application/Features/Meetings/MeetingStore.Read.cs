using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    // A meeting joined to its work item, its project and its state: a removed meeting is never read.
    private const string From = """
        FROM meeting m
        JOIN work_item w ON w.id = m.work_item_id
        JOIN project p ON p.id = w.project_id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        """;

    // What the meeting page shows of a collapsed transcript: its size and the opening, without sending the text (SHIP-2373).
    // Only the single read pays for it; the list selects nulls so MeetingRow maps the same columns for both.
    private const string TranscriptStatsForGet = """
               CASE WHEN coalesce(m.transcript, '') <> '' THEN (SELECT count(*) FROM regexp_split_to_table(m.transcript, '\n') AS l(line) WHERE btrim(l.line) <> '')::int END AS TranscriptLineCount,
               CASE WHEN coalesce(m.transcript, '') <> '' THEN (SELECT count(*) FROM regexp_split_to_table(m.transcript, '\s+') AS w(word) WHERE w.word <> '')::int END AS TranscriptWordCount,
               nullif(left(regexp_replace(m.transcript, '^\s+', ''), 100), '') AS TranscriptPreview,
        """;

    private const string TranscriptStatsForList = """
               NULL::int AS TranscriptLineCount, NULL::int AS TranscriptWordCount, NULL::text AS TranscriptPreview,
        """;

    private const string ColumnsHead = """
        SELECT w.key, w.title, m.started_at AS StartedAt, m.duration_minutes AS DurationMinutes, m.source, m.external_id AS ExternalId, m.summary,
               CASE WHEN @includeTranscript THEN m.transcript END AS transcript,
               coalesce(m.transcript <> '', false) AS HasTranscript,
        """;

    private const string ColumnsTail = """
               m.transcript_edited_at AS TranscriptEditedAt, editor.name AS TranscriptEditedBy,
               (SELECT count(*) FROM work_item_link l WHERE l.archived_at IS NULL AND (l.source_id = w.id OR l.target_id = w.id))::int AS LinkCount,
               (SELECT count(*) FROM attachment a WHERE a.work_item_id = w.id AND a.archived_at IS NULL)::int AS AttachmentCount,
               w.revision, p.key AS ProjectKey,
               coalesce((SELECT jsonb_agg(jsonb_build_object('position', t.sort_order, 'name', t.name_text, 'memberId', t.user_id, 'memberName', u.name) ORDER BY t.sort_order)
                         FROM meeting_attendee t LEFT JOIN app_user u ON u.id = t.user_id
                         WHERE t.work_item_id = m.work_item_id), '[]'::jsonb)::text AS Attendees
        """;

    private const string ColumnsForGet = ColumnsHead + TranscriptStatsForGet + ColumnsTail;

    private const string Columns = ColumnsHead + TranscriptStatsForList + ColumnsTail;

    private const string EditorJoin = " LEFT JOIN app_user editor ON editor.id = m.transcript_edited_by ";

    // Who added the meeting and when: read for one meeting only, so list queries carry no extra joins (the list columns are NULL here).
    private const string ListAdded = ", NULL::timestamptz AS AddedAt, NULL::text AS AddedByName, NULL::text AS AddedByAgent";

    private const string GetAdded = ", w.created_at AS AddedAt, coalesce(first_rev.agent_name, creator.name) AS AddedByName, first_rev.agent_name AS AddedByAgent";

    private const string AddedJoins = """
         LEFT JOIN app_user creator ON creator.id = w.created_by
         LEFT JOIN revision first_rev ON first_rev.work_item_id = w.id AND first_rev.rev = 1
        """;

    private const string GetSql = ColumnsForGet + GetAdded + " " + From + EditorJoin + AddedJoins + " WHERE w.key = @key";

    private const string Filters = """
         WHERE w.project_id = @projectId
           AND (@from::timestamptz IS NULL OR m.started_at >= @from)
           AND (@to::timestamptz IS NULL OR m.started_at <= @to)
           AND (@externalId::text IS NULL OR m.external_id = @externalId)
           AND (@attendeeId::uuid IS NULL AND @attendeeText::text IS NULL OR EXISTS (
                SELECT 1 FROM meeting_attendee a
                WHERE a.work_item_id = m.work_item_id AND (a.user_id = @attendeeId OR lower(a.name_text) = lower(@attendeeText))))
           AND (NOT @unlinked OR NOT EXISTS (
                SELECT 1 FROM work_item_link l WHERE l.archived_at IS NULL AND (l.source_id = w.id OR l.target_id = w.id)))
           AND NOT EXISTS (
                SELECT 1 FROM unnest(@words::text[]) AS t(word)
                WHERE position(lower(t.word) in lower(w.title)) = 0 AND position(lower(t.word) in lower(coalesce(m.summary, ''))) = 0)
        """;

    private const string ListSql = Columns + ListAdded + " " + From + EditorJoin + Filters + " ORDER BY m.started_at DESC, w.number DESC";

    private const string CountSql = "SELECT count(*)::int " + From + Filters;

    // The distinct names kept as text across the project's meetings that are not removed (one name per spelling ignoring case), A to Z, at most TextAttendeeLimit.
    private const int TextAttendeeLimit = 200;

    private const string TextAttendeesSql = """
        SELECT min(a.name_text)
        FROM meeting_attendee a
        JOIN meeting m ON m.work_item_id = a.work_item_id
        JOIN work_item w ON w.id = m.work_item_id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.project_id = @projectId AND a.user_id IS NULL AND btrim(a.name_text) <> ''
        GROUP BY lower(a.name_text)
        ORDER BY lower(a.name_text), min(a.name_text)
        LIMIT @limit
        """;

    // The one read every meeting DTO comes from. The transcript is selected only when asked for.
    private async Task<MeetingRow> ReadAsync(string key, bool includeTranscript, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<MeetingRow>(new CommandDefinition(GetSql, new { key, includeTranscript }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Meeting not found.");
    }

    private async Task<MeetingDto> ReadDtoAsync(string key, bool includeTranscript, CancellationToken cancellationToken)
        => (await ReadAsync(key, includeTranscript, cancellationToken)).ToDto(viewerZone, ScribeWorksEnv.Read(configuration));
}
