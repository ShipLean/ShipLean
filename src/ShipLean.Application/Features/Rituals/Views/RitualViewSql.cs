using ShipLean.Application.Identity;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.Rituals.Views;

// The statements of the views. A run is always read with RunColumns and RunJoins, on a table aliased `u`, so the list, the pages of runs and
// one run build their text from the same row. Each lateral join reads at most one activity, and only for the session state that shows it,
// so a page of runs makes one statement however many runs it holds.
internal static class RitualViewSql
{
    public const string RunColumns = """
        u.id AS Id, u.trigger AS Trigger, u.scheduled_for AS ScheduledFor, u.created_at AS CreatedAt, u.outcome AS Outcome, u.reason AS Reason,
        u.missed_count AS MissedCount, u.late_limit_minutes AS LateLimitMinutes, u.seen_at AS SeenAt, u.agent_session_id AS SessionId,
        s.state AS SessionState, s.end_reason AS EndReason, s.end_detail AS EndDetail, s.ended_at AS EndedAt, c.name AS ConnectionName,
        starter.name AS StartedByName, actor.name AS ActsAsName, activity.text AS ActivityText, question.body AS Question,
        closing.body AS ClosingMessage, stopper.name AS StoppedByName
        """;

    public const string RunJoins = """
        LEFT JOIN app_user actor ON actor.id = u.acts_as
        LEFT JOIN app_user starter ON starter.id = u.started_by
        LEFT JOIN agent_session s ON s.id = u.agent_session_id
        LEFT JOIN agent_connection c ON c.id = s.connection_id
        LEFT JOIN LATERAL (
            SELECT coalesce(a.body, nullif(btrim(concat_ws(' ', a.action, a.parameter)), '')) AS text
            FROM agent_activity a
            WHERE a.session_id = s.id AND s.state = 'working' AND a.type IN ('thought', 'action') AND a.replaced_at IS NULL
            ORDER BY a.created_at DESC, a.id DESC LIMIT 1) activity ON true
        LEFT JOIN LATERAL (
            SELECT a.body
            FROM agent_activity a
            WHERE a.session_id = s.id AND s.state = 'inputRequired' AND a.type = 'elicitation' AND a.replaced_at IS NULL
            ORDER BY a.created_at DESC, a.id DESC LIMIT 1) question ON true
        LEFT JOIN LATERAL (
            SELECT a.body
            FROM agent_activity a
            WHERE a.session_id = s.id AND s.state = 'completed' AND a.type = 'response' AND a.replaced_at IS NULL
            ORDER BY a.created_at DESC, a.id DESC LIMIT 1) closing ON true
        LEFT JOIN LATERAL (
            SELECT d.body #>> '{agentActivity,user,name}' AS name
            FROM agent_delivery d
            WHERE d.session_id = s.id AND s.state = 'canceled' AND d.action = 'prompted' AND d.body #>> '{agentActivity,signal}' = 'stop'
            ORDER BY d.seq DESC LIMIT 1) stopper ON true
        """;

    // The rituals of a project with the newest run of each, in one statement: the next run first, then the ones that are off by name.
    public const string List = $"""
        SELECT r.id AS RitualId, r.name AS Name, r.cron AS Cron, r.enabled AS Enabled, r.next_due_at AS NextDueAt, {RunColumns}
        FROM ritual r
        LEFT JOIN LATERAL (SELECT x.id FROM ritual_run x WHERE x.ritual_id = r.id ORDER BY x.created_at DESC, x.id DESC LIMIT 1) newest ON true
        LEFT JOIN ritual_run u ON u.id = newest.id
        {RunJoins}
        WHERE r.project_id = @projectId
        ORDER BY NOT r.enabled, r.next_due_at, lower(r.name), r.id
        """;

    public const string ConnectionMissing = """
        SELECT NOT EXISTS (SELECT 1 FROM project p JOIN agent_connection c ON c.id = p.agent_connection_id AND c.archived_at IS NULL WHERE p.id = @projectId)
        """;

    public const string Detail = $"""
        SELECT r.id AS Id, r.name AS Name, r.prompt AS Prompt, r.cron AS Cron, r.enabled AS Enabled, r.next_due_at AS NextDueAt, r.saved_by AS SavedById,
               u.name AS SavedByName, u.initials AS SavedByInitials, u.avatar_colour AS SavedByColour, {UserRefs.PhotoUrlSql} AS SavedByPhotoUrl,
               EXISTS (SELECT 1 FROM project_member m WHERE m.project_id = r.project_id AND m.user_id = r.saved_by AND m.archived_at IS NULL) AS SavedByIsMember,
               r.saved_at AS SavedAt, own.name AS OwnConnectionName, shared.name AS ProjectConnectionName,
               (SELECT count(*) FROM ritual_run x WHERE x.ritual_id = r.id)::int AS RunCount,
               (SELECT min(x.created_at) FROM ritual_run x WHERE x.ritual_id = r.id) AS FirstRunAt
        FROM ritual r
        JOIN app_user u ON u.id = r.saved_by
        JOIN project p ON p.id = r.project_id
        LEFT JOIN agent_connection own ON own.id = r.connection_id
        LEFT JOIN agent_connection shared ON shared.id = p.agent_connection_id AND shared.archived_at IS NULL
        WHERE r.id = @ritualId AND r.project_id = @projectId
        """;

    // The ritual's next due time, which is null while it is off. No row: no such ritual in this project.
    public const string RitualHead = "SELECT r.next_due_at AS NextDueAt FROM ritual r WHERE r.id = @ritualId AND r.project_id = @projectId";

    public const string Page = $"""
        SELECT {RunColumns}
        FROM ritual_run u
        {RunJoins}
        WHERE u.ritual_id = @ritualId AND (@beforeCreatedAt::timestamptz IS NULL OR (u.created_at, u.id) < (@beforeCreatedAt::timestamptz, @beforeId::uuid))
        ORDER BY u.created_at DESC, u.id DESC
        LIMIT @take
        """;

    public const string Run = $"""
        SELECT {RunColumns}
        FROM ritual_run u
        {RunJoins}
        WHERE u.id = @runId AND u.ritual_id = @ritualId
        """;

    public const string BeforeRun = "SELECT created_at FROM ritual_run WHERE id = @runId AND ritual_id = @ritualId";

    public const string RunSession = "SELECT agent_session_id AS SessionId, created_at AS CreatedAt FROM ritual_run WHERE id = @runId AND ritual_id = @ritualId";

    // Rituals that need attention: a run waits for an answer, or a failed, stale or blocked run has not been opened.
    public const string Mark = """
        SELECT count(*)::int
        FROM ritual r
        WHERE r.project_id = @projectId
          AND (EXISTS (SELECT 1 FROM agent_session s WHERE s.ritual_id = r.id AND s.mode = 'ritual' AND s.state = 'inputRequired')
               OR EXISTS (SELECT 1 FROM ritual_run u LEFT JOIN agent_session s ON s.id = u.agent_session_id
                          WHERE u.ritual_id = r.id AND u.seen_at IS NULL AND (u.outcome = 'blocked' OR s.state IN ('failed', 'stale'))))
        """;

    // Marks the run and every older run of the ritual, except a run whose session is still live: that one is opened again when it has ended, so
    // a run that fails later still counts in the mark. A run without a session (skipped, blocked, missed) is never live.
    public const string Seen = $"""
        UPDATE ritual_run SET seen_at = @now, seen_by = @userId
        WHERE ritual_id = @ritualId AND seen_at IS NULL AND (created_at, id) <= (@createdAt, @runId)
          AND NOT EXISTS (SELECT 1 FROM agent_session s WHERE s.id = ritual_run.agent_session_id AND s.state IN {AgentSessionLiveStates.Sql})
        """;
}
