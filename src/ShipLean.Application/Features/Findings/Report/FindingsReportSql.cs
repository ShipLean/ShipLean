namespace ShipLean.Application.Features.Findings.Report;

// The counts of findings_report. "Current" is from @from to @now, "before" the same length ending at @from.
internal static class FindingsReportSql
{
    public const string AppName = "SELECT findings_app_name FROM project WHERE id = @projectId";

    public const string InstallationExists =
        "SELECT EXISTS (SELECT 1 FROM finding_installation WHERE project_id = @projectId AND installation = @installation)";

    // The events of the project in both periods, in one installation or all.
    private const string InPeriods =
        "e.project_id = @projectId AND e.at >= @before AND e.at <= @now AND (@installation::text IS NULL OR e.installation = @installation)";

    // NULL where no event carries a person.
    private const string Counts =
        """
        NULLIF(count(DISTINCT e.person) FILTER (WHERE e.at >= @from), 0)::int AS People,
        count(e.id) FILTER (WHERE e.at >= @from)::int AS Uses,
        count(e.id) FILTER (WHERE e.at < @from)::int AS UsesBefore
        """;

    // Each number is held to a size whose sum can't overflow: anyone may send the largest number there is.
    private const string NumberTotal =
        "sum(LEAST(GREATEST(e.number, -1e300::float8), 1e300::float8)) FILTER (WHERE e.at >= @from AND e.number IS NOT NULL) AS NumberTotal";

    public const string ActivePeople =
        "SELECT NULLIF(count(DISTINCT e.person), 0)::int FROM finding e WHERE " + InPeriods + " AND e.at >= @from";

    // A row for each source a listed name has ever arrived under; one with no source for a name that never has.
    public const string ListedNames =
        "SELECT l.name AS Name, n.source AS Source, " + Counts + ", " + NumberTotal + " " +
        "FROM unnest(@names) AS l(name) " +
        "LEFT JOIN finding_name n ON n.project_id = @projectId AND n.name = l.name " +
        "LEFT JOIN finding e ON " + InPeriods + " AND e.name = n.name AND e.source = n.source " +
        "GROUP BY l.name, n.source ORDER BY Uses DESC, l.name COLLATE \"C\", n.source";

    public const string MostUsedNames =
        "SELECT e.name AS Name, e.source AS Source, " + Counts + ", " + NumberTotal + " FROM finding e " +
        "WHERE " + InPeriods + " GROUP BY e.name, e.source ORDER BY Uses DESC, e.name COLLATE \"C\", e.source LIMIT 50";

    public const string Together = "SELECT " + Counts + " FROM finding e WHERE " + InPeriods + " AND e.name = ANY(@names)";

    // The 20 most used values, then the events without the tag.
    public const string ByTag =
        "SELECT Value, People, Uses, UsesBefore FROM (" +
        "SELECT t.*, row_number() OVER (PARTITION BY Value IS NULL ORDER BY Uses DESC, Value COLLATE \"C\") AS place FROM (" +
        "SELECT e.tags ->> @byTag AS Value, " + Counts + " FROM finding e WHERE " + InPeriods + " AND e.name = ANY(@names) GROUP BY 1" +
        ") t) ranked WHERE place <= 20 ORDER BY Value IS NULL, place";
}
