using System.Globalization;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Data;

// The Features finished two sprints before the demo's sprint, so their results have two full sprints of numbers. Sprints are the
// project's unarchived ones in (start_date, end_date, id) order, whether closed or not. A Feature belongs by the UTC date it was
// completed, not by its stories' sprints: after the end of the sprint three back (so a gap between sprints counts), or from the start
// of the sprint two back when there is none, and no later than that sprint's end. So each Feature is listed in one demo.
internal static class SprintDemoEarlierResults
{
    internal const int MaxTextLength = 600;

    private const string Sql =
        """
        WITH cur AS (
            SELECT id, project_id, start_date, end_date FROM sprint WHERE id = @sprintId
        ), earlier AS (
            SELECT sp.name, sp.start_date, sp.end_date, row_number() OVER (ORDER BY sp.start_date DESC, sp.end_date DESC, sp.id DESC) AS back
            FROM cur
            JOIN sprint sp ON sp.project_id = cur.project_id AND sp.archived_at IS NULL
                 AND (sp.start_date, sp.end_date, sp.id) < (cur.start_date, cur.end_date, cur.id)
        )
        SELECT two.name AS Sprint, to_char(two.end_date + 1, 'YYYY-MM-DD') AS NumbersFrom, to_char(cur.end_date, 'YYYY-MM-DD') AS NumbersTo,
               p.key AS ProjectKey, w.key AS Key, w.title AS Title, COALESCE(w.goal, '') AS Goal, w.description AS Description,
               w.measure::text AS MeasureJson, to_char(finished.day, 'YYYY-MM-DD') AS FinishedOn
        FROM cur
        JOIN project p ON p.id = cur.project_id
        JOIN earlier two ON two.back = 2
        LEFT JOIN earlier three ON three.back = 3
        JOIN work_item w ON w.project_id = cur.project_id AND w.type = 'feature'
        JOIN state s ON s.id = w.state_id AND s.category = 'completed'
        CROSS JOIN LATERAL (SELECT (w.state_changed_at AT TIME ZONE 'UTC')::date AS day) finished
        WHERE finished.day >= COALESCE(three.end_date + 1, two.start_date) AND finished.day <= two.end_date
        ORDER BY w.number
        """;

    // Null when there is no sprint two back or nothing was finished in it. Cut says whether a goal or a measure was cut.
    public static async Task<(SprintDemoResults? Results, bool Cut)> ReadAsync(NpgsqlConnection connection, Guid sprintId, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<Row>(new CommandDefinition(Sql, new { sprintId }, cancellationToken: cancellationToken))).ToList();
        if (rows.Count == 0)
        {
            return (null, false);
        }

        var cut = false;
        var features = rows.Select(row => new SprintDemoResultsFeature(
            row.Key, row.Title, $"/p/{row.ProjectKey}/items/{row.Key}", Limit(row.Goal, ref cut), Measure(row.Description, row.MeasureJson, ref cut), Date(row.FinishedOn))).ToList();
        return (new SprintDemoResults(rows[0].Sprint, Date(rows[0].NumbersFrom), Date(rows[0].NumbersTo), features), cut);
    }

    private static string? Measure(string description, string? measureJson, ref bool cut)
    {
        var measure = DemoWhy.Extract(description, measureJson).Measure;
        // The stored field has limits of its own, and its result comes last, so it is never cut.
        return measure is null || measureJson is not null ? measure : Limit(measure, ref cut);
    }

    private static string Limit(string text, ref bool cut)
    {
        var trimmed = text.Trim();
        if (trimmed.Length <= MaxTextLength)
        {
            return trimmed;
        }
        cut = true;
        return trimmed[..MaxTextLength];
    }

    private static DateOnly Date(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed record Row(string Sprint, string NumbersFrom, string NumbersTo, string ProjectKey, string Key, string Title, string Goal, string Description, string? MeasureJson, string FinishedOn);
}
