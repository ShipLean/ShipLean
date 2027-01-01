namespace ShipLean.Application.Features.Findings.View;

// The SQL of the Findings page (K6). Every read of finding takes one project's rows from @from (56 days back) to @now through
// ix_finding_project_at; @currentFrom (28 days back) splits them into the last 28 days and the 28 before. @installation is the
// chosen one, or null for all.
internal static class FindingsViewSql
{
    private const string InReach = "project_id = @projectId AND at >= @from AND at <= @now";
    private const string Chosen = "(CAST(@installation AS text) IS NULL OR installation = @installation)";

    // The app's name, whether anything has ever arrived, and whether the chosen installation is one of the project's.
    public const string Project =
        """
        SELECT p.findings_app_name AS appName,
               EXISTS (SELECT 1 FROM finding_name n WHERE n.project_id = p.id) AS hasNames,
               CAST(@installation AS text) IS NULL
                   OR EXISTS (SELECT 1 FROM finding_installation i WHERE i.project_id = p.id AND i.installation = @installation) AS knownInstallation
        FROM project p
        WHERE p.id = @projectId
        """;

    // The installations with an event in the 56 days, and the chosen one whether or not it has one. Never filtered by the choice.
    public const string Installations =
        $"""
        SELECT i.installation AS name, i.first_at AS firstAt
        FROM finding_installation i
        LEFT JOIN (
            SELECT installation, count(*) FILTER (WHERE at >= @currentFrom) AS uses
            FROM finding
            WHERE {InReach}
            GROUP BY installation) u ON u.installation = i.installation
        WHERE i.project_id = @projectId AND (u.installation IS NOT NULL OR i.installation = @installation)
        ORDER BY coalesce(u.uses, 0) DESC, i.installation
        """;

    public const string ActivePeople =
        $"""
        SELECT count(DISTINCT person)::int
        FROM finding
        WHERE {InReach} AND at >= @currentFrom AND {Chosen}
        """;

    // One row per name and source, with how many there are before the cut.
    public const string Names =
        $"""
        SELECT name, source,
               (count(*) FILTER (WHERE at >= @currentFrom))::int AS uses,
               (count(*) FILTER (WHERE at < @currentFrom))::int AS usesBefore,
               (count(DISTINCT person) FILTER (WHERE at >= @currentFrom))::int AS people,
               (count(*) OVER ())::int AS total
        FROM finding
        WHERE {InReach} AND {Chosen}
        GROUP BY name, source
        ORDER BY uses DESC, name, source
        LIMIT @limit
        """;

    // The tool calls of the last 28 days by agent, with the total over every agent.
    public const string Agents =
        $"""
        SELECT coalesce(agent, 'Unknown') AS name, count(*)::int AS calls, (sum(count(*)) OVER ())::int AS total
        FROM finding
        WHERE {InReach} AND at >= @currentFrom AND source = 'mcp' AND {Chosen}
        GROUP BY 1
        ORDER BY calls DESC, name
        LIMIT @limit
        """;
}
