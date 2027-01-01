using Dapper;
using ShipLean.Application.Features.Findings.View;

namespace ShipLean.WebApi.Tests.Findings.View;

// The page's reads of finding go through ix_finding_project_at. A class of its own: its rows stay out of the other tests'
// database.
[TestFixture]
public class FindingsViewPlanTests : FindingsViewFixture
{
    [Test]
    public async Task FindingsView_WhenTheTableHas200000Rows_ShouldReadThroughTheProjectAndTimeIndex()
    {
        await using var project = await ArrangeAsync();
        await using var other = await ArrangeAsync();
        var now = TimeProvider.System.GetUtcNow();
        // One row in a hundred is this project's, and all are within the 56 days, so only project and time together narrow it.
        await project.Connection.ExecuteAsync(
            """
            INSERT INTO finding (project_id, at, received_at, source, installation, name, person, library)
            SELECT CASE WHEN n % 100 = 0 THEN @projectId ELSE @otherId END, @now - (n % 4000000) * interval '1 second', @now, 'mcp',
                   'app.example.com', 'name.' || (n % 50), int4send(n % 500), 'test'
            FROM generate_series(1, 200000) AS n;
            ANALYZE finding;
            """,
            new { projectId = project.ProjectId, otherId = other.ProjectId, now });

        var plans = new List<string>();
        foreach (var sql in new[] { FindingsViewSql.Installations, FindingsViewSql.ActivePeople, FindingsViewSql.Names, FindingsViewSql.Agents })
        {
            plans.Add(string.Join('\n', await project.Connection.QueryAsync<string>(
                "EXPLAIN " + sql,
                new { projectId = project.ProjectId, installation = (string?)null, now, currentFrom = now.AddDays(-28), from = now.AddDays(-56), limit = 10 })));
        }

        plans.ShouldAllBe(plan => plan.Contains("ix_finding_project_at") && !plan.Contains("Seq Scan on finding "), string.Join("\n\n", plans));
    }
}
