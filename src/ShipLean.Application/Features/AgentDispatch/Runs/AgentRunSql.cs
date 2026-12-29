namespace ShipLean.Application.Features.AgentDispatch.Runs;

// The statements of the runs list. `role` is the viewer's role in the run's project, null when they are not a member; what the run is
// about and why it ended only reach the row, and the text the search reads, when there is one. The detail of a failed delivery is for
// project admins (AgentSessionVisibility), so a member's search doesn't read it either.
internal static class AgentRunSql
{
    private const string Matching = """
        WITH run AS (
            SELECT s.id, s.mode, s.state, s.connection_id, s.created_at, s.last_activity_at, s.ended_at, s.end_reason, s.end_detail, s.design_name,
                   c.name AS connection_name, p.key AS project_key, u.name AS started_by, m.role, w.key AS item_key,
                   coalesce(w.title, r.name) AS title, r.id AS ritual_id, rr.id AS ritual_run_id,
                   concat_ws(' ', s.id, c.name, p.key, p.name, u.name,
                       CASE WHEN m.role IS NOT NULL THEN concat_ws(' ', w.key, w.title, r.name, s.design_name) END,
                       CASE WHEN m.role = 'admin' OR (m.role IS NOT NULL AND s.end_reason <> 'deliveryFailed') THEN s.end_detail END) AS search_text
            FROM agent_session s
            JOIN agent_connection c ON c.id = s.connection_id
            LEFT JOIN work_item w ON w.id = s.work_item_id
            LEFT JOIN ritual r ON r.id = s.ritual_id
            LEFT JOIN ritual_run rr ON rr.agent_session_id = s.id
            JOIN project p ON p.id = coalesce(w.project_id, r.project_id)
            JOIN app_user u ON u.id = s.created_by
            LEFT JOIN project_member m ON m.project_id = p.id AND m.user_id = @viewerId AND m.archived_at IS NULL
        ), matching AS (
            SELECT * FROM run
            WHERE (@connectionId::uuid IS NULL OR connection_id = @connectionId)
              AND (@mode::text IS NULL OR mode = @mode)
              AND (@state::text IS NULL OR state = @state)
              AND NOT EXISTS (SELECT 1 FROM unnest(@patterns::text[]) AS pattern WHERE run.search_text NOT ILIKE pattern)
        )
        """;

    public const string Total = $"{Matching} SELECT count(*)::int FROM matching";

    public const string Page = $"""
        {Matching}
        SELECT id AS Id, mode AS Mode, state AS State, connection_name AS ConnectionName, project_key AS ProjectKey, role AS Role, title AS Title,
               item_key AS ItemKey, design_name AS DesignName, ritual_id AS RitualId, ritual_run_id AS RitualRunId, started_by AS StartedByName,
               created_at AS StartedAt, last_activity_at AS LastActivityAt, ended_at AS EndedAt, end_reason AS EndReason, end_detail AS EndDetail
        FROM matching
        WHERE @before::uuid IS NULL OR (created_at, id) < (SELECT b.created_at, b.id FROM agent_session b WHERE b.id = @before)
        ORDER BY created_at DESC, id DESC
        LIMIT @take
        """;

    public const string ProjectOf = """
        SELECT coalesce(w.project_id, r.project_id)
        FROM agent_session s LEFT JOIN work_item w ON w.id = s.work_item_id LEFT JOIN ritual r ON r.id = s.ritual_id
        WHERE s.id = @id
        """;
}
