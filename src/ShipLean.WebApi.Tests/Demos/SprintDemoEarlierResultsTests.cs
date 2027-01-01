using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Retros;

namespace ShipLean.WebApi.Tests.Demos;

// The demo data's EarlierResults. Every test has a project of its own with a two-week demo sprint, 16 February to 1 March 2026, and arranges
// the sprints before it that it needs.
[TestFixture]
public class SprintDemoEarlierResultsTests : ApiFixture
{
    private static readonly Guid Joel = SeedIds.Users.Joel;
    private static readonly DateOnly ThreeBack = new(2026, 1, 5);
    private static readonly DateOnly TwoBack = new(2026, 1, 19);
    private static readonly DateOnly OneBack = new(2026, 2, 2);
    private static readonly DateOnly Next = new(2026, 3, 2);

    [Test]
    public async Task EarlierResults_WhenFinishedTwoSprintsAgo_ShouldListItWithItsMeasureAndDates()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        var checkout = await world.FinishedAsync("Checkout", At(1, 28), description: "## Why\n\nShoppers drop out.\n\n- **Measure:** Completion rate.", goal: "One step");
        var coupons = await world.FinishedAsync("Coupons", At(1, 20));

        var results = (await world.ReadAsync()).EarlierResults.ShouldNotBeNull();

        (results.Sprint, results.NumbersFrom, results.NumbersTo).ShouldBe(("Two back", new DateOnly(2026, 2, 2), new DateOnly(2026, 3, 1)));
        var key = await world.KeyAsync(checkout);
        results.Features.Select(feature => feature.Key).ShouldBe([key, await world.KeyAsync(coupons)]);
        results.Features[0].ShouldBe(new SprintDemoResultsFeature(
            key, "Checkout", $"/p/{world.Project.Key}/items/{key}", "One step", "Completion rate.", new DateOnly(2026, 1, 28)));
    }

    [Test]
    public async Task EarlierResults_WhenFinishedOnTheLastDay_ShouldListIt()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("Last day", new DateTimeOffset(2026, 2, 1, 23, 59, 59, TimeSpan.Zero));

        var data = await world.ReadAsync();

        Titles(data).ShouldBe(["Last day"]);
        data.EarlierResults!.Features[0].FinishedOn.ShouldBe(new DateOnly(2026, 2, 1));
    }

    [Test]
    public async Task EarlierResults_WhenFinishedTheDayAfter_ShouldLeaveItForTheNextDemo()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        var next = await world.SprintAsync("Next", Next);
        await world.FinishedAsync("Last day", At(2, 1));
        await world.FinishedAsync("Day after", new DateTimeOffset(2026, 2, 2, 0, 0, 0, TimeSpan.Zero));

        var data = await world.ReadAsync();
        var later = await world.ReadAsync(next);

        Titles(data).ShouldBe(["Last day"]);
        Titles(later).ShouldBe(["Day after"]);
    }

    [Test]
    public async Task EarlierResults_WhenFinishedInTheGapBeforeThatSprint_ShouldListItInOneDemoOnly()
    {
        await using var world = await WorldAsync();
        // Three back ends on 15 January and two back starts on the 19th.
        await world.SprintAsync("Three back", new DateOnly(2026, 1, 2));
        await world.SprintAsync("Two back", TwoBack);
        var previous = await world.SprintAsync("One back", OneBack);
        await world.FinishedAsync("In the gap", At(1, 17));
        await world.FinishedAsync("Before the gap", At(1, 15));

        var data = await world.ReadAsync();
        var before = await world.ReadAsync(previous);

        Titles(data).ShouldBe(["In the gap"]);
        Titles(before).ShouldBe(["Before the gap"]);
    }

    [Test]
    public async Task EarlierResults_WhenItsStoriesAreInTwoSprints_ShouldListItInOneDemoOnly()
    {
        await using var world = await WorldAsync();
        var oldest = await world.SprintAsync("Three back", ThreeBack);
        var twoBack = await world.SprintAsync("Two back", TwoBack);
        var previous = await world.SprintAsync("One back", OneBack);
        var feature = await world.FinishedAsync("Two sprints of stories", At(1, 28));
        await world.ItemAsync("story", parent: feature, sprint: oldest);
        await world.ItemAsync("story", parent: feature, sprint: twoBack);

        var data = await world.ReadAsync();
        var before = await world.ReadAsync(previous);

        Titles(data).ShouldBe(["Two sprints of stories"]);
        before.EarlierResults.ShouldBeNull();
    }

    [Test]
    public async Task EarlierResults_WhenNotCompletedOrInAnotherProject_ShouldLeaveItOut()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("Closed", At(1, 28));
        await world.FinishedAsync("Active", At(1, 28), state: "Active");
        await world.FinishedAsync("Removed", At(1, 28), state: "Removed");
        var other = await ArrangedProject.CreateAsync(world.Connection, (Joel, ProjectRole.Member));
        var elsewhere = await new WorkItemBuilder(other.Id).WithType("feature").WithTitle("Elsewhere").WithStateNamed("Closed").InsertAsync(world.Connection);
        await world.StateChangedAsync(elsewhere, At(1, 28));
        var story = await world.ItemAsync("story", state: "Closed");
        await world.StateChangedAsync(story, At(1, 28));

        var data = await world.ReadAsync();

        Titles(data).ShouldBe(["Closed"]);
    }

    [Test]
    public async Task EarlierResults_WhenThereIsNoMeasure_ShouldListItWithANullMeasure()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("No measure", At(1, 28), description: "## Why\n\nShoppers drop out.");

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem().Measure.ShouldBeNull();
        data.Truncated.ShouldBeFalse();
    }

    [TestCase(DemoMeasures.FieldOnly)]
    [TestCase(DemoMeasures.DescriptionOnly)]
    [TestCase(DemoMeasures.Both)]
    [TestCase(DemoMeasures.SuggestedOnly)]
    [TestCase(DemoMeasures.UsageToConfirm)]
    [TestCase(DemoMeasures.Neither)]
    public async Task EarlierResults_ShouldTakeTheMeasureFromTheFieldElseTheDescriptionAndNeverAPlaceholder(string source)
    {
        var (description, field, expected) = DemoMeasures.Case(source);
        await using var world = await WorldWithThreeSprintsBackAsync();
        var feature = await world.FinishedAsync("Reporting", At(1, 28), description: description);
        await DemoMeasures.SaveAsync(Host.Services, feature, field);
        // Saving moves nothing, but the Feature has to stay finished two sprints back.
        await world.StateChangedAsync(feature, At(1, 28));

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem().Measure.ShouldBe(expected);
    }

    [Test]
    public async Task EarlierResults_WhenTheFieldHasAResult_ShouldCarryItInTheLine()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        var feature = await world.FinishedAsync("Reporting", At(1, 28));
        await DemoMeasures.SaveAsync(Host.Services, feature, DemoMeasures.Field with { Result = new FeatureMeasureResult("7 a week", new DateOnly(2026, 2, 20), true) });

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem().Measure.ShouldBe($"{DemoMeasures.FieldLine} · result 7 a week on 2026-02-20, met");
    }

    // The result is the last part of the line, so a cut would lose the one thing this chapter is for.
    [Test]
    public async Task EarlierResults_WhenTheFieldIsLong_ShouldKeepItsResult()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        var feature = await world.FinishedAsync("Reporting", At(1, 28));
        var measure = new FeatureMeasure(
            new string('w', 300), new string('d', 200), new string('t', 200), "30 Nov 2026", new string('s', 200), new FeatureMeasureResult("7 a week", new DateOnly(2026, 2, 20), true));
        await DemoMeasures.SaveAsync(Host.Services, feature, measure);

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem().Measure.ShouldNotBeNull().ShouldEndWith(" · result 7 a week on 2026-02-20, met");
        data.Truncated.ShouldBeFalse();
    }

    [Test]
    public async Task EarlierResults_WhenThereIsNoSprintTwoBack_ShouldBeNull()
    {
        await using var world = await WorldAsync();
        await world.SprintAsync("One back", OneBack);
        await world.FinishedAsync("Recent", At(2, 5));
        await world.FinishedAsync("Older", At(1, 28));

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldBeNull();
    }

    [Test]
    public async Task EarlierResults_WhenNothingWasFinished_ShouldBeNull()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("Too old", At(1, 10));
        await world.FinishedAsync("Too new", At(2, 5));

        var data = await world.ReadAsync();

        data.EarlierResults.ShouldBeNull();
    }

    [Test]
    public async Task EarlierResults_WhenThereIsNoSprintThreeBack_ShouldStartAtThatSprintsStart()
    {
        await using var world = await WorldAsync();
        await world.SprintAsync("Two back", TwoBack);
        await world.SprintAsync("One back", OneBack);
        await world.FinishedAsync("First day", new DateTimeOffset(2026, 1, 19, 0, 0, 0, TimeSpan.Zero));
        await world.FinishedAsync("The day before", new DateTimeOffset(2026, 1, 18, 23, 59, 59, TimeSpan.Zero));

        var data = await world.ReadAsync();

        Titles(data).ShouldBe(["First day"]);
    }

    [Test]
    public async Task EarlierResults_WhenASprintBetweenIsArchived_ShouldCountPastIt()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.Connection.ExecuteAsync("UPDATE sprint SET archived_at = now() WHERE project_id = @id AND name = 'One back'", new { id = world.Project.Id });
        await world.FinishedAsync("Three sprints ago", At(1, 10));
        await world.FinishedAsync("Two sprints ago", At(1, 28));

        var data = await world.ReadAsync();

        Titles(data).ShouldBe(["Three sprints ago"]);
        data.EarlierResults!.Sprint.ShouldBe("Three back");
    }

    [Test]
    public async Task EarlierResults_WhenTheMeasureIsLong_ShouldCutItAndSetTruncated()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("Long", At(1, 28), description: "## Why\n\n- **Measure:** " + new string('m', 700), goal: "Ship it");

        var data = await world.ReadAsync();

        var feature = data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem();
        feature.Measure.ShouldBe(new string('m', 600));
        feature.Goal.ShouldBe("Ship it");
        data.Truncated.ShouldBeTrue();
    }

    [Test]
    public async Task EarlierResults_WhenTheGoalIsLong_ShouldCutItAndSetTruncated()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("Long", At(1, 28), goal: new string('g', 700));

        var data = await world.ReadAsync();

        var feature = data.EarlierResults.ShouldNotBeNull().Features.ShouldHaveSingleItem();
        feature.Goal.ShouldBe(new string('g', 600));
        data.Truncated.ShouldBeTrue();
    }

    [Test]
    public async Task EarlierResults_WhenTheDataIsOverTheBudget_ShouldKeepTheWholeList()
    {
        await using var world = await WorldWithThreeSprintsBackAsync();
        await world.FinishedAsync("First", At(1, 28));
        await world.FinishedAsync("Second", At(1, 29));
        var data = await world.ReadAsync();

        var cut = SprintDemoDataBudget.Apply(data, maxBytes: 1);

        cut.Truncated.ShouldBeTrue();
        Titles(cut).ShouldBe(["First", "Second"]);
    }

    private static DateTimeOffset At(int month, int day) => new(2026, month, day, 12, 0, 0, TimeSpan.Zero);

    private static IEnumerable<string> Titles(SprintDemoData data) => data.EarlierResults?.Features.Select(feature => feature.Title) ?? [];

    private async Task<World> WorldAsync()
    {
        var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member));
        var sprint = await RetroArrangement.SprintAsync(connection, project.Id, "Demo sprint", new DateOnly(2026, 2, 16), new DateOnly(2026, 3, 1));
        return new World(connection, project, sprint, Host.Services);
    }

    private async Task<World> WorldWithThreeSprintsBackAsync()
    {
        var world = await WorldAsync();
        await world.SprintAsync("Three back", ThreeBack);
        await world.SprintAsync("Two back", TwoBack);
        await world.SprintAsync("One back", OneBack);
        return world;
    }

    // The arranged project and its demo sprint. It owns the connection until the test ends.
    private sealed class World(NpgsqlConnection connection, ArrangedProject project, Guid sprint, IServiceProvider services) : IAsyncDisposable
    {
        public NpgsqlConnection Connection { get; } = connection;

        public ArrangedProject Project { get; } = project;

        public ValueTask DisposeAsync() => Connection.DisposeAsync();

        public async Task<SprintDemoData> ReadAsync(Guid? of = null)
        {
            using var scope = services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ISprintDemoData>().ReadAsync(of ?? sprint);
        }

        public async Task<Guid> SprintAsync(string name, DateOnly start)
            => await RetroArrangement.SprintAsync(Connection, Project.Id, name, start, start.AddDays(13));

        public async Task<Guid> ItemAsync(string type, Guid? parent = null, Guid? sprint = null, string? state = null)
        {
            var builder = new WorkItemBuilder(Project.Id).WithType(type);
            if (parent is { } parentId)
            {
                builder.WithParent(parentId);
            }
            if (sprint is { } sprintId)
            {
                builder.WithSprint(sprintId);
            }
            if (state is not null)
            {
                builder.WithStateNamed(state);
            }
            return await builder.InsertAsync(Connection);
        }

        // A Feature that moved to its state at the given time.
        public async Task<Guid> FinishedAsync(string title, DateTimeOffset at, string state = "Closed", string description = "", string? goal = null)
        {
            var id = await new WorkItemBuilder(Project.Id).WithType("feature").WithTitle(title).WithStateNamed(state).InsertAsync(Connection);
            await Connection.ExecuteAsync("UPDATE work_item SET description = @description, goal = @goal WHERE id = @id", new { id, description, goal });
            await StateChangedAsync(id, at);
            return id;
        }

        public async Task StateChangedAsync(Guid id, DateTimeOffset at)
            => await Connection.ExecuteAsync("UPDATE work_item SET state_changed_at = @at WHERE id = @id", new { id, at });

        public async Task<string> KeyAsync(Guid id)
            => await Connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }) ?? throw new InvalidOperationException();
    }
}
