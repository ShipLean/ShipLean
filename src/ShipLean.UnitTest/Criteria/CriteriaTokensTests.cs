using System.Text.Json;
using ShipLean.Application.Criteria;
using ShipLean.Contracts.Persisted;
using ShipLean.TestSupport.Contracts.Criteria;
using ShipLean.TestSupport.Contracts.Users;

namespace ShipLean.UnitTest.Criteria;

// The estimate field: a whole number of tokens of at least 0, past the range of an int.
public sealed class CriteriaTokensTests
{
    private const long ThreeBillion = 3_000_000_000;

    private readonly CriteriaEvaluator _evaluator = new(new SettableCurrentUser { Id = Guid.NewGuid() });

    [TestCase("0", true)]
    [TestCase("3000000000", true)]
    [TestCase("-1", false)]
    [TestCase("1.5", false)]
    [TestCase("\"60k\"", false)]
    public void Validate_WhenEstimateValue_ShouldAcceptOnlyAWholeNumberOfTokens(string json, bool valid)
    {
        var criteria = One(CriteriaOp.Equal, JsonDocument.Parse(json).RootElement);

        _evaluator.Validate(criteria).Count.ShouldBe(valid ? 0 : 1);
    }

    [Test]
    public void Matches_WhenEstimateIsPastAnInt_ShouldCompareAsANumber()
    {
        var item = new JsonFieldValues(JsonSerializer.SerializeToElement(new { estimateTokens = ThreeBillion }));

        _evaluator.Matches(One(CriteriaOp.GreaterThan, ThreeBillion - 1), item).ShouldBeTrue();
        _evaluator.Matches(One(CriteriaOp.Equal, ThreeBillion), item).ShouldBeTrue();
        _evaluator.Matches(One(CriteriaOp.LessThan, ThreeBillion), item).ShouldBeFalse();
    }

    [Test]
    public void Sql_WhenEstimateListed_ShouldBindLongsForTheShownEstimate()
    {
        var sql = _evaluator.ToSql(One(CriteriaOp.In, new[] { 1, ThreeBillion }), "w");

        sql.Where.ShouldContain("work_item_estimates(w.project_id, ARRAY[w.id]) wie)) = ANY(");
        sql.Parameters.Values.Single().ShouldBeOfType<long[]>().ShouldBe([1L, ThreeBillion]);
    }

    private static CriteriaJson One(CriteriaOp op, object value)
        => new(CriteriaMatch.All, [new CriteriaClause(FieldIds.EstimateTokens, op, JsonSerializer.SerializeToElement(value))]);
}
