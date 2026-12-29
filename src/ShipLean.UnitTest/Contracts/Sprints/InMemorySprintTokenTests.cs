using ShipLean.Application.Fakes.Estimates;
using ShipLean.Application.Fakes.Metrics;
using ShipLean.Application.Fakes.Projects;
using ShipLean.Application.Fakes.Sprints;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.UnitTest.Contracts.Sprints;

// The sprint fakes on a project that estimates in tokens (SHIP-177 contract C6), as SprintTokenApiTests has it on Postgres.
public sealed class InMemorySprintTokenTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

    private InMemoryPlanning _world = null!;
    private InMemoryTokenEstimates _estimates = null!;
    private Guid _project;
    private Guid _ended;
    private Guid _next;

    [SetUp]
    public void CreateWorld()
    {
        _world = new InMemoryPlanning();
        _estimates = new InMemoryTokenEstimates();
        _project = _world.AddProject("TOK", "Tokens");
        _estimates.UseTokens(_project);
        _ended = _world.AddSprint(_project, "Sprint 1", Today.AddDays(-28), Today.AddDays(-15));
        _next = _world.AddSprint(_project, "Sprint 2", Today.AddDays(7), Today.AddDays(20));
    }

    [Test]
    public async Task Metrics_WhenProjectInTokens_ShouldTotalAndLeaveTheBurndownEmpty()
    {
        Add(_ended, 60_000);
        Add(_ended, null);

        var metrics = await new InMemorySprintMetrics(_world, _estimates).GetSprintAsync(_ended);

        metrics.Tokens.ShouldBe(new TokenTotalDto(60_000, 60_000, 1));
        (metrics.Committed, metrics.Completed, metrics.Remaining).ShouldBe((0m, 0m, 0m));
        metrics.Burndown.ShouldBeEmpty();
    }

    [Test]
    public async Task VelocityAndForecast_WhenProjectInTokens_ShouldBeEmpty()
    {
        var metrics = new InMemorySprintMetrics(_world, _estimates);

        var velocity = await metrics.GetVelocityAsync(_project);

        velocity.Sprints.ShouldBeEmpty();
        (velocity.Average, velocity.Override).ShouldBe((0m, (decimal?)null));
        (await metrics.GetForecastAsync(_project)).Sprints.ShouldBeEmpty();
    }

    [Test]
    public async Task Capacity_WhenProjectInTokens_ShouldBeEmptyAndRefuseAPut()
    {
        var store = new InMemorySprintStore(_world, estimates: _estimates);

        var capacity = await store.GetCapacityAsync(_next);
        var refused = await Should.ThrowAsync<ApiException>(() => store.PutCapacityAsync(_next, new SprintCapacityPut([], 30)));

        capacity.Members.ShouldBeEmpty();
        (capacity.TeamTotal, capacity.VelocityDefault).ShouldBe((0m, 0m));
        refused.Message.ShouldBe("This project estimates in tokens, so sprints have no capacity.");
    }

    [Test]
    public async Task Rollover_WhenProjectInTokens_ShouldCarryTokens()
    {
        Add(_ended, 60_000);
        Add(_next, 10_000);

        var rollover = await new InMemorySprintStore(_world, estimates: _estimates).GetRolloverAsync(_ended);

        rollover.Items.ShouldHaveSingleItem().Tokens!.Own.ShouldBe(60_000);
        rollover.Items[0].Points.ShouldBeNull();
        rollover.NextSprintTokens.ShouldBe(new TokenTotalDto(10_000, 10_000, 0));
        (rollover.NextSprintCapacity, rollover.NextSprintPoints).ShouldBe(((decimal?)null, 0m));
    }

    [Test]
    public async Task Metrics_WhenAnItemIsRemoved_ShouldLeaveItOut()
    {
        Add(_ended, 60_000);
        _world.RemoveItem(Add(_ended, 999_000), Today);

        var metrics = await new InMemorySprintMetrics(_world, _estimates).GetSprintAsync(_ended);

        metrics.Tokens.ShouldBe(new TokenTotalDto(60_000, 60_000, 0));
    }

    [Test]
    public async Task Rollover_WhenAnItemOfTheNextSprintIsRemoved_ShouldLeaveItOut()
    {
        Add(_next, 10_000);
        _world.RemoveItem(Add(_next, 999_000), Today);

        var rollover = await new InMemorySprintStore(_world, estimates: _estimates).GetRolloverAsync(_ended);

        rollover.NextSprintTokens.ShouldBe(new TokenTotalDto(10_000, 10_000, 0));
    }

    [Test]
    public async Task Recompute_WhenProjectInTokens_ShouldChangeNothing()
    {
        var member = _world.AddUser("Sam Sample", "sam@example.com");
        _world.AddMember(_project, member, ProjectRole.Member);
        var inPoints = new InMemorySprintStore(_world);
        await inPoints.PutCapacityAsync(_next, new SprintCapacityPut([new MemberCapacityPut(member, 5, null)], 20));
        _world.SetWorkingDays(_project, [1]);

        var changed = await new InMemorySprintCapacityRecompute(_world, estimates: _estimates).RecomputeAsync(_project, null);

        changed.ShouldBeEmpty();
        (await inPoints.GetCapacityAsync(_next)).TeamTotal.ShouldBe(10m);
    }

    private Guid Add(Guid sprint, long? tokens)
    {
        var id = _world.AddItem(_project, WorkItemTypeId.Story, null, sprint);
        _estimates.Put(new InMemoryEstimateItem(_project, id, null, WorkItemTypeId.Story, StateCategory.Proposed, tokens));
        return id;
    }
}
