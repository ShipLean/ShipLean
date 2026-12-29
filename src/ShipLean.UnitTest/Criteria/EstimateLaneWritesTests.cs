using System.Text.Json;
using ShipLean.Application.Criteria;
using ShipLean.Application.Features.Boards.View;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.Users;
using Shouldly;

namespace ShipLean.UnitTest.Criteria;

// Lanes on the estimate: what a drop writes, and the limit of a clause's value.
public sealed class EstimateLaneWritesTests
{
    private readonly Guid _me = Guid.NewGuid();

    [Test]
    public void Drop_WhenLaneIsAnEstimate_ShouldWriteTheCardsOwn()
    {
        var lane = Lane(CriteriaOp.Equal, 60_000L);

        LaneWrites.CanDropInto(lane, EstimateUnit.Tokens).ShouldBeTrue();
        LaneWrites.Entering(lane, _me).ShouldBe(new WorkItemChanges { EstimateTokens = new FieldSet<long?>(60_000) });
    }

    [Test]
    public void Drop_WhenLaneIsNoEstimate_ShouldClearTheCardsOwn()
    {
        var lane = Lane(CriteriaOp.IsEmpty, null);

        LaneWrites.CanDropInto(lane, EstimateUnit.Tokens).ShouldBeTrue();
        LaneWrites.Entering(lane, _me).ShouldBe(new WorkItemChanges { EstimateTokens = new FieldSet<long?>(null) });
    }

    [Test]
    public void Drop_WhenLaneLeftIsAnEstimate_ShouldClearTheCardsOwn()
    {
        LaneWrites.Leaving([Lane(CriteriaOp.Equal, 60_000L)]).ShouldBe(new WorkItemChanges { EstimateTokens = new FieldSet<long?>(null) });
    }

    // In a points project every card shows no estimate, and the stored one must survive a drag.
    [Test]
    public void Drop_WhenLaneLeftIsNoEstimate_ShouldLeaveTheStoredOne()
    {
        LaneWrites.Leaving([Lane(CriteriaOp.IsEmpty, null)]).ShouldBe(new WorkItemChanges());
    }

    [Test]
    public void Drop_WhenLaneIsNoPoints_ShouldStillRefuse()
    {
        LaneWrites.CanDropInto(One(FieldIds.Points, CriteriaOp.IsEmpty, null), EstimateUnit.Tokens).ShouldBeFalse();
    }

    // One clause on the unit the project doesn't use is enough to refuse, whatever the others are.
    [TestCase(EstimateUnit.Points, true)]
    [TestCase(EstimateUnit.Tokens, false)]
    public void Drop_WhenOneClauseOfTheLaneIsPoints_ShouldOnlyAcceptItInAPointsProject(EstimateUnit unit, bool accepted)
    {
        var lane = new CriteriaJson(CriteriaMatch.All, [.. One(FieldIds.Priority, CriteriaOp.Equal, 1).Clauses, .. One(FieldIds.Points, CriteriaOp.Equal, 3).Clauses]);

        LaneWrites.CanDropInto(lane, unit).ShouldBe(accepted);
        LaneWrites.SetsHiddenEstimate(lane, unit).ShouldBe(!accepted);
    }

    [TestCase(999_000_000_000_000, true)]
    [TestCase(999_000_000_000_001, false)]
    public void Validate_WhenEstimateIsAtTheLimit_ShouldAcceptNoMore(long tokens, bool valid)
    {
        new CriteriaEvaluator(new SettableCurrentUser { Id = _me }).Validate(Lane(CriteriaOp.Equal, tokens)).Count.ShouldBe(valid ? 0 : 1);
    }

    private static CriteriaJson Lane(CriteriaOp op, long? value) => One(FieldIds.EstimateTokens, op, value);

    private static CriteriaJson One(string field, CriteriaOp op, long? value)
        => new(CriteriaMatch.All, [new CriteriaClause(field, op, JsonSerializer.SerializeToElement(value))]);
}
