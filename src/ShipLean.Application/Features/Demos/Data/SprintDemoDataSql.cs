namespace ShipLean.Application.Features.Demos.Data;

// The SQL behind the sprint's demo data (K7). Nothing here selects retro_failure_log, root_cause, a comment body, an author, an agent
// name or a retro role: those name who said something or carry raw failure material. Review rounds are counted by the comment's
// prefix only. The one comment body read is the answer to a delay's question, which is that delay's cause. Aliases: w work item, s state.
internal static class SprintDemoDataSql
{
    public const string SprintAndProject =
        """
        SELECT sp.name AS SprintName, sp.goal AS SprintGoal, to_char(sp.start_date, 'YYYY-MM-DD') AS StartDate, to_char(sp.end_date, 'YYYY-MM-DD') AS EndDate,
               (sp.rollover_status = 'decided') AS Closed,
               p.key AS ProjectKey, p.name AS ProjectName, p.repo_url AS RepoUrl, p.repo_base_branch AS BaseBranch, COALESCE(d.environment, '') AS Environment,
               p.id AS ProjectId
        FROM sprint sp
        JOIN project p ON p.id = sp.project_id
        LEFT JOIN project_demo_settings d ON d.project_id = p.id
        WHERE sp.id = @sprintId
        """;

    public const string Features =
        """
        SELECT w.id AS Id, w.key AS Key, w.title AS Title, s.name AS State, COALESCE(w.goal, '') AS Goal, w.description AS Description, w.measure::text AS MeasureJson
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        WHERE w.id = ANY(@featureIds)
        ORDER BY w.number
        """;

    // The sprint's stories and bugs: the Feature they hang under (null when the parent is not a Feature), then by key. Actions and hidden types are not story or bug.
    public const string Stories =
        """
        SELECT w.id AS Id, CASE WHEN w.parent_type = 'feature' THEN w.parent_id END AS FeatureId, w.key AS Key, w.type AS Type, w.title AS Title, s.name AS State,
               w.story_points::numeric AS Points, left(w.description, @summaryLength + 1) AS Summary, w.acceptance_criteria::text AS Criteria
        FROM work_item w
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.sprint_id = @sprintId AND w.type = ANY(@types)
        ORDER BY w.number
        """;

    public const string Tasks =
        """
        SELECT w.parent_id AS StoryId, w.title AS Title, s.name AS State
        FROM work_item w
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.parent_id = ANY(@storyIds) AND w.type = 'task'
        ORDER BY w.backlog_order, w.id
        """;

    // The live members of each Feature's plan: its stories, and their tasks, with their keys (SHIP-2330 joins stories to the timeline by key).
    private const string PlanMembers =
        """
        WITH plan_members AS (
            SELECT w.id AS member_id, w.parent_id AS feature_id, 'story' AS kind, w.tags AS tags, w.key AS key, w.number AS number
            FROM work_item w
            JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
            WHERE w.parent_id = ANY(@featureIds) AND w.type = 'story'
            UNION ALL
            SELECT t.id, st.parent_id, 'task', t.tags, t.key, t.number
            FROM work_item t
            JOIN state ts ON ts.id = t.state_id AND ts.category <> 'removed'
            JOIN work_item st ON st.id = t.parent_id AND st.type = 'story' AND st.parent_id = ANY(@featureIds)
            JOIN state ss ON ss.id = st.state_id AND ss.category <> 'removed'
            WHERE t.type = 'task'
        )
        """;

    public const string PlanShape = PlanMembers + " SELECT feature_id AS FeatureId, kind AS Kind, tags AS Tags, key AS Key FROM plan_members ORDER BY number";

    public const string PlanReviews =
        PlanMembers +
        """
         SELECT m.feature_id AS FeatureId, count(*)::int AS Rounds
        FROM comment c
        JOIN plan_members m ON m.member_id = c.work_item_id AND m.kind = 'task'
        WHERE c.archived_at IS NULL AND c.body LIKE @reviewPrefix
        GROUP BY m.feature_id
        """;

    // Pull request links sit on the tasks that report them; the Feature's are the distinct addresses under it.
    public const string PullRequests =
        PlanMembers +
        """
         , members AS (
            SELECT member_id, feature_id FROM plan_members
            UNION ALL
            SELECT id, id FROM work_item WHERE id = ANY(@featureIds)
        )
        SELECT m.feature_id AS FeatureId, l.url AS Url
        FROM work_item_link l
        JOIN members m ON m.member_id = l.source_id
        WHERE l.link_type = 'url' AND l.archived_at IS NULL AND l.title LIKE @pullRequestPrefix
        ORDER BY l.created_at, l.id
        """;

    // An agent session's run log is left out (D10: admin-only, and the demo data goes to an agent for whoever made the demo).
    public const string Attachments =
        """
        SELECT work_item_id AS FeatureId, name AS Name
        FROM attachment a
        WHERE work_item_id = ANY(@featureIds) AND archived_at IS NULL
          AND NOT EXISTS (SELECT 1 FROM agent_session s WHERE s.run_log_attachment_id = a.id)
        ORDER BY created_at, name, id
        """;

    // The sprint's live retros and their live points, each with the Feature it counts for (null when none): a Feature's own retro, or a
    // story's or bug's under it. An action item's retro belongs to no Feature. A theme is the point's current one: a merge repoints points.
    public const string RetroPoints =
        """
        WITH retro_root AS (
            SELECT rt.id AS retro_id, rt.created_at,
                   CASE WHEN w.type = 'feature' THEN w.id
                        WHEN w.type IN ('story', 'bug') AND pf.id IS NOT NULL THEN pf.id END AS root_id
            FROM retrospective rt
            LEFT JOIN work_item w ON w.id = rt.work_item_id
            LEFT JOIN work_item pf ON pf.id = w.parent_id AND pf.type = 'feature'
            WHERE rt.sprint_id = @sprintId AND rt.archived_at IS NULL
        )
        SELECT rr.root_id AS FeatureId, p.category AS Category, left(p.text, @textLength + 1) AS Text, th.name AS Theme
        FROM retro_root rr
        JOIN retro_point p ON p.retrospective_id = rr.retro_id AND p.archived_at IS NULL
        LEFT JOIN retro_theme th ON th.id = p.theme_id
        ORDER BY rr.created_at, rr.retro_id, p.position, p.id
        """;

    // A sprint's analysis is its newest unarchived one of sprint scope.
    private const string FromNewestAnalysis =
        """
         FROM retro_analysis a
        WHERE a.sprint_id = sp.id AND a.scope_kind = 'sprint' AND a.archived_at IS NULL
        ORDER BY a.created_at DESC, a.id DESC LIMIT 1
        """;

    // What an analysis says about each delay. An unexplained one with an answered question takes the answer as its cause. It ends inside
    // the action item's join, so that a reader can narrow which items give their key, and then pick the analyses.
    public const string DelayCausesSelect =
        """
        SELECT d.feature_id AS FeatureId, d.kind AS Kind, COALESCE(d.cause, c.body) AS Cause, d.proposed_change AS ProposedChange, w.key AS ActionKey
        FROM retro_analysis_delay d
        LEFT JOIN question q ON q.id = d.question_id AND q.state = 'answered'
        LEFT JOIN comment c ON c.id = q.answer_comment_id AND c.archived_at IS NULL
        LEFT JOIN (work_item w JOIN state s ON s.id = w.state_id AND s.category <> 'removed') ON w.id = d.action_work_item_id
        """;

    public const string DelayCauses =
        DelayCausesSelect +
        """

        WHERE d.analysis_id =
         (SELECT a.id FROM retro_analysis a
         WHERE a.sprint_id = @sprintId AND a.scope_kind = 'sprint' AND a.archived_at IS NULL
         ORDER BY a.created_at DESC, a.id DESC LIMIT 1)
        """;

    // The last closed sprint before this one whose analysis looked for delays, with the counts of the delays it stored. An analysis
    // looked when it stored a delay, or was saved after a close that recorded its time: one from before delays were stored would
    // otherwise read as none found.
    public const string EarlierSprintDelays =
        """
        SELECT sp.id AS SprintId, sp.name AS Name, count(d.id)::int AS Total,
               (count(d.id) FILTER (WHERE d.cause IS NOT NULL AND d.proposed_change IS NOT NULL))::int AS Explained
        FROM sprint cur
        JOIN sprint sp ON sp.project_id = cur.project_id AND sp.rollover_status = 'decided' AND sp.archived_at IS NULL
             AND (sp.start_date, sp.end_date, sp.id) < (cur.start_date, cur.end_date, cur.id)
        JOIN LATERAL (
        SELECT a.id, a.created_at
        """ + FromNewestAnalysis +
        """
        ) newest ON true
        LEFT JOIN retro_analysis_delay d ON d.analysis_id = newest.id
        WHERE cur.id = @sprintId AND (d.id IS NOT NULL OR (sp.closed_at IS NOT NULL AND newest.created_at >= sp.closed_at))
        GROUP BY sp.id, sp.name, sp.start_date, sp.end_date
        ORDER BY sp.start_date DESC, sp.end_date DESC, sp.id DESC
        LIMIT 1
        """;

    public const string ItemTitles = "SELECT key AS Key, title AS Title FROM work_item WHERE project_id = @projectId AND key = ANY(@keys)";

    // retro_action.point_id is not read: retro_action_point replaced it.
    public const string Actions =
        """
        SELECT w.key AS Key, w.title AS Title, s.name AS State
        FROM retro_action ra
        JOIN work_item w ON w.id = ra.work_item_id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE ra.raised_sprint_id = @sprintId
        ORDER BY w.number
        """;
}
