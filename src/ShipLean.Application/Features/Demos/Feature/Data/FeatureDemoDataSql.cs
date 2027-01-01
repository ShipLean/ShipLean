using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Demos.Feature.Reads;
using ShipLean.Application.Features.WorkItems.Reads.Tree;

namespace ShipLean.Application.Features.Demos.Feature.Data;

// The SQL behind a Feature demo's data, beside what it shares with the sprint's (SprintDemoDataSql). The same rule holds: no failure
// log, root cause, comment body, author, agent name or retro role. Nothing here asks who is reading. Aliases: w work item, s state.
internal static class FeatureDemoDataSql
{
    public static readonly string Feature = $"SELECT {FeatureDemoRow.Columns} {FeatureDemoRow.From} WHERE w.id = @featureId AND w.type = 'feature'";

    public const string Project =
        """
        SELECT p.key AS Key, p.name AS Name, p.repo_url AS RepoUrl, p.repo_base_branch AS BaseBranch, COALESCE(d.environment, '') AS Environment
        FROM project p
        LEFT JOIN project_demo_settings d ON d.project_id = p.id
        WHERE p.id = @projectId
        """;

    public const string ItemIds = "SELECT id AS Id, key AS Key FROM work_item WHERE project_id = @projectId AND key = ANY(@keys)";

    public const string Stories =
        """
        SELECT w.id AS Id, NULL::uuid AS FeatureId, w.key AS Key, w.type AS Type, w.title AS Title, s.name AS State,
               w.story_points::numeric AS Points, left(w.description, @summaryLength + 1) AS Summary, w.acceptance_criteria::text AS Criteria
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        WHERE w.id = ANY(@storyIds)
        """;

    // The live points of the live retros on the Feature and on everything under it, with where each retro hangs.
    public const string RetroPoints =
        TreeSql.DescendantsCte +
        """

        SELECT w.id AS ItemId, w.type AS Type, w.parent_id AS ParentId, p.id AS PointId, p.category AS Category,
               left(p.text, @textLength + 1) AS Text, th.name AS Theme
        FROM (SELECT id FROM tree UNION SELECT unnest(@roots)) t
        JOIN work_item w ON w.id = t.id
        JOIN retrospective rt ON rt.work_item_id = w.id AND rt.archived_at IS NULL
        JOIN retro_point p ON p.retrospective_id = rt.id AND p.archived_at IS NULL
        LEFT JOIN retro_theme th ON th.id = p.theme_id
        ORDER BY rt.created_at, rt.id, p.position, p.id
        """;

    // The demo Feature's own analysis: its newest unarchived one of Feature scope. Not one of a Feature under it.
    private const string NewestAnalysis =
        """
         (SELECT a.id FROM retro_analysis a
         WHERE a.feature_id = @featureId AND a.scope_kind = 'feature' AND a.archived_at IS NULL
         ORDER BY a.created_at DESC, a.id DESC LIMIT 1)
        """;

    // For each part, the delays of its own Feature as that Feature's newest unarchived analysis of Feature scope has them.
    private const string PartDelays =
        """
         JOIN (SELECT DISTINCT ON (a.feature_id) a.id, a.feature_id FROM retro_analysis a
               WHERE a.feature_id = ANY(@partIds) AND a.scope_kind = 'feature' AND a.archived_at IS NULL
               ORDER BY a.feature_id, a.created_at DESC, a.id DESC) newest ON newest.id = d.analysis_id AND newest.feature_id = d.feature_id
        """;

    // An analysis can send its action items to another project: such an item gives no key, as it is not in ActionItems either.
    public const string DelayCauses = SprintDemoDataSql.DelayCausesSelect + " AND w.project_id = @projectId\n" + PartDelays;

    // The action items the Feature's analysis raised or added to, those of the delays each part takes its causes from, and those linked
    // to the points of its retros. No sprint is needed.
    // An action item of another project stays out: the video is for this project's members.
    public const string Actions =
        """
        SELECT w.key AS Key, w.title AS Title, s.name AS State
        FROM work_item w
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.project_id = @projectId AND w.id IN (
            SELECT ap.work_item_id FROM retro_action_point ap WHERE ap.point_id = ANY(@pointIds) AND ap.archived_at IS NULL
            UNION
            SELECT d.action_work_item_id FROM retro_analysis_delay d
        """ + PartDelays +
        """

            UNION
            SELECT fx.action_work_item_id FROM retro_pattern pt JOIN retro_pattern_fix fx ON fx.pattern_id = pt.id WHERE pt.analysis_id =
        """ + NewestAnalysis +
        """
        )
        ORDER BY w.number
        """;
}
