using System.Text.Json;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.Features.WorkItems;

// One live work_item_link row with its target's key and title, and for a url link the state a webhook last reported for
// it (link_state) and, when a webhook added it, why.
internal sealed record WorkItemLinkRow(
    Guid Id,
    Guid SourceId,
    string TypeText,
    Guid? TargetId,
    string? TargetKey,
    string? TargetTitle,
    string? Url,
    string? Title,
    string? AddedVia,
    string? MatchedOn,
    string? CardState,
    string? CardTitle,
    DateTimeOffset? CardAsOf,
    string? CardSource,
    bool Incoming,
    DateTimeOffset? MeetingStartedAt,
    string? MeetingSummary)
{
    // A link to or from a meeting is listed only when the meeting is in the anchor's project, is not removed, and the project has
    // Meetings on (D17: off hides meeting links, like get_work_item omits meetings; the rows are kept). Three parts in one query: the links each item owns, the Related links to a meeting that the other end made (they read as the
    // anchor's own links, so a meeting and the item it is linked to list each other whichever way the link was made; MeetingStartedAt
    // is set when the end shown is a meeting), and (Incoming) the Caused by links other items made to it, which read as
    // rows of the item they point at (sourceId = the Task, targetId = the Bug) so a Task's read can list the Bugs it caused.
    public const string Select =
        """
        SELECT x.id, x.sourceId, x.typeText, x.targetId, x.targetKey, x.targetTitle, x.url, x.title, x.addedVia, x.matchedOn,
               x.cardState, x.cardTitle, x.cardAsOf, x.cardSource, x.incoming, x.meetingStartedAt, x.meetingSummary
        FROM (
            SELECT l.id, l.source_id AS sourceId, l.link_type AS typeText, l.target_id AS targetId, t.key AS targetKey,
                   t.title AS targetTitle, l.url, l.title, l.added_via AS addedVia, l.matched_on AS matchedOn,
                   ls.state AS cardState, ls.title AS cardTitle, ls.as_of AS cardAsOf, ls.source AS cardSource, false AS incoming, mt.started_at AS meetingStartedAt, mt.summary AS meetingSummary, l.created_at AS createdAt
            FROM work_item_link l
            JOIN work_item a ON a.id = l.source_id
            JOIN project ap ON ap.id = a.project_id
            LEFT JOIN work_item t ON t.id = l.target_id
            LEFT JOIN state ts ON ts.id = t.state_id
            LEFT JOIN meeting mt ON mt.work_item_id = l.target_id
            LEFT JOIN link_state ls ON l.link_type = 'url' AND ls.url_key = link_url_key(l.url)
            WHERE l.source_id = ANY(@ids) AND l.archived_at IS NULL
              AND (mt.work_item_id IS NULL OR (t.project_id = a.project_id AND ts.category <> 'removed' AND ap.meetings_enabled))
            UNION ALL
            SELECT l.id, l.target_id, l.link_type, l.source_id, o.key, o.title, NULL, NULL, NULL, NULL,
                   NULL, NULL, NULL::timestamptz, NULL, false, ms.started_at, ms.summary, l.created_at
            FROM work_item_link l
            JOIN work_item o ON o.id = l.source_id
            JOIN work_item a ON a.id = l.target_id
            JOIN project ap ON ap.id = a.project_id
            JOIN state os ON os.id = o.state_id
            LEFT JOIN meeting ms ON ms.work_item_id = l.source_id
            WHERE l.target_id = ANY(@ids) AND l.link_type = 'related' AND l.archived_at IS NULL
              AND ((ms.work_item_id IS NOT NULL AND o.project_id = a.project_id AND os.category <> 'removed' AND ap.meetings_enabled)
                   OR (ms.work_item_id IS NULL AND EXISTS (SELECT 1 FROM meeting mx WHERE mx.work_item_id = l.target_id)))
            UNION ALL
            SELECT l.id, l.target_id, l.link_type, l.source_id, b.key, b.title, NULL, NULL, NULL, NULL,
                   NULL, NULL, NULL::timestamptz, NULL, true, NULL::timestamptz, NULL, l.created_at
            FROM work_item_link l
            JOIN work_item b ON b.id = l.source_id
            WHERE l.target_id = ANY(@ids) AND l.link_type = 'causedBy' AND l.archived_at IS NULL
        ) x
        ORDER BY x.createdAt, x.id
        """;

    // What a write needs of an item's links (the snapshot it diffs and revises): only the links the item owns, whatever they point at,
    // with none of the read model's card state, meeting rows or incoming links. Same columns as Select, so the same row type reads it.
    // A bulk write runs this once for the whole batch (ids = ANY) and a single patch once, so it stays one indexed lookup on source_id.
    // Writes only: a reader needs Select (meeting links both ways, behind the project's meetings-enabled gate).
    public const string OwnedSelect =
        """
        SELECT l.id, l.source_id AS sourceId, l.link_type AS typeText, l.target_id AS targetId, t.key AS targetKey,
               t.title AS targetTitle, l.url, l.title, NULL AS addedVia, NULL AS matchedOn,
               NULL AS cardState, NULL AS cardTitle, NULL::timestamptz AS cardAsOf, NULL AS cardSource, false AS incoming,
               NULL::timestamptz AS meetingStartedAt, NULL AS meetingSummary
        FROM work_item_link l
        LEFT JOIN work_item t ON t.id = l.target_id
        WHERE l.source_id = ANY(@ids) AND l.archived_at IS NULL
        ORDER BY l.created_at, l.id
        """;

    public static string TypeToDb(LinkType type) => JsonNamingPolicy.CamelCase.ConvertName(type.ToString());

    public LinkType Type => Enum.Parse<LinkType>(TypeText, ignoreCase: true);

    public LinkSnapshot ToSnapshot() => new(Id, Type == LinkType.Url
        ? new LinkValue(Type, null, null, Url, Title)
        : new LinkValue(Type, TargetId, TargetKey, null, null));

    public LinkDto ToDto(DateTimeOffset now, TimeZoneInfo zone) => new(
        Id,
        Type,
        TargetId,
        TargetKey,
        TargetId is null ? Title : TargetTitle,
        Url,
        CardState is not null && CardAsOf is { } asOf && CardSource is not null
            ? new LinkCardDto(Enum.Parse<LinkCardState>(CardState, ignoreCase: true), CardTitle, asOf, DisplayDate.Relative(asOf, now, zone), Enum.Parse<WebhookProvider>(CardSource, ignoreCase: true))
            : null,
        AddedVia is not null && MatchedOn is not null
            ? new AutoLinkDto(Enum.Parse<WebhookProvider>(AddedVia, ignoreCase: true), Enum.Parse<AutoLinkMatch>(MatchedOn, ignoreCase: true))
            : null,
        MeetingStartedAt is { } startedAt ? new LinkMeetingDto(startedAt, DisplayDate.DayTime(startedAt, zone), MeetingSummary) : null);
}
