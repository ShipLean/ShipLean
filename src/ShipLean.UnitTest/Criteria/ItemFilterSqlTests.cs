using System.Text.Json;
using Dapper;
using ShipLean.Application.Criteria;
using ShipLean.Application.Features.Search.Ranking;
using ShipLean.Contracts;
using ShipLean.Contracts.Persisted;

namespace ShipLean.UnitTest.Criteria;

// The criteria part of a search's item filters: the project's sprints setting is looked at only when a clause is on sprint.
[TestFixture]
public sealed class ItemFilterSqlTests
{
    [Test]
    public void Build_WhenNoClauseIsOnSprint_ShouldAddTheOneFragment()
    {
        var sql = Build(new CriteriaClause(FieldIds.Priority, CriteriaOp.Equal, JsonSerializer.SerializeToElement(1)));

        sql.ShouldBe(" AND ((coalesce((w.priority = @c1_0), false)))");
    }

    [Test]
    public void Build_WhenAClauseIsOnSprint_ShouldChooseByTheProjectsSetting()
    {
        var sql = Build(new CriteriaClause(FieldIds.Sprint, CriteriaOp.IsEmpty, JsonSerializer.SerializeToElement<object?>(null)));

        sql.ShouldBe(" AND CASE WHEN w.project_id IN (SELECT id FROM project WHERE sprints_enabled) THEN (coalesce((w.sprint_id IS NULL), false)) ELSE (true) END");
    }

    private static string Build(CriteriaClause clause)
    {
        var criteria = new CriteriaJson(CriteriaMatch.All, [clause]);
        var query = new CandidateQuery("text", [Guid.NewGuid()], null, null, IncludeClosed: true, false, criteria, null);
        return ItemFilterSql.Build(query, new CriteriaEvaluator(new NoUser()), new DynamicParameters());
    }

    private sealed class NoUser : ICurrentUser
    {
        public Guid Id => throw new InvalidOperationException("No signed-in user.");
    }
}
