using Dapper;
using Npgsql;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Backlog.Stories;

namespace ShipLean.WebApi.Tests.Backlog;

// The backlogs in a token project (SHIP-177 contract C3). The tests share one database, so each sets the unit it needs and
// reads the groups that hold other tests' items as a difference.
[TestFixture]
public class BacklogTokenApiTests : ApiFixture
{
    private static readonly string Backlog = $"api/projects/{SeedIds.Projects.Ship}/backlog";
    private static readonly string Levels = $"api/projects/{SeedIds.Projects.Ship}/backlogs";

    [Test]
    public async Task Tree_WhenFeatureHasNoOwnEstimate_ShouldShowTheSumOfItsStories()
    {
        await using var connection = await ProjectAsync("tokens");
        var epic = await AddAsync(connection, "epic");
        var feature = await AddAsync(connection, "feature", epic);
        var first = await AddAsync(connection, "story", feature, 30_000);
        await AddAsync(connection, "story", feature, 40_000);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 5 WHERE id = ANY(@ids)", new { ids = new[] { feature, first } });

        var view = await Api.GetBacklogAsync($"{Backlog}?mode=tree");

        var group = Row(view.Rows, feature);
        group.Tokens.ShouldBe(new TokenEstimateDto(null, 70_000, 70_000, 0, false));
        group.Points.ShouldBeNull();
        group.ChildPoints.ShouldBeNull();
        Row(view.Rows, epic).Tokens.ShouldBe(new TokenEstimateDto(null, 70_000, 70_000, 0, false));
        Row(view.Rows, first).Tokens.ShouldBe(new TokenEstimateDto(30_000, null, 30_000, 0, false));
        Row(view.Rows, first).Points.ShouldBeNull();
        view.Rows.ShouldAllBe(row => row.Tokens != null);
    }

    [Test]
    public async Task Tree_WhenFiltered_ShouldKeepTheWholeSum()
    {
        await using var connection = await ProjectAsync("tokens");
        var feature = await AddAsync(connection, "feature");
        var tagged = await AddAsync(connection, "story", feature, 10_000);
        await AddAsync(connection, "story", feature, 20_000);
        var orphan = await AddAsync(connection, "story", estimate: 1_000);
        await AddAsync(connection, "story", estimate: 2_000);
        await connection.ExecuteAsync("UPDATE work_item SET tags = ARRAY['Narrow'] WHERE id = ANY(@ids)", new { ids = new[] { tagged, orphan } });
        const string filter = """{"match":"all","clauses":[{"field":"tags","op":"contains","value":"Narrow"}]}""";

        var whole = await Api.GetBacklogAsync($"{Backlog}?mode=tree");
        var view = await Api.GetBacklogAsync($"{Backlog}?mode=tree&filter={Uri.EscapeDataString(filter)}");

        view.Rows.Count(row => row.Kind == BacklogRowKind.Item).ShouldBe(2);
        Row(view.Rows, feature).Tokens.ShouldBe(new TokenEstimateDto(null, 30_000, 30_000, 0, false));
        NoParent(view.Rows).Tokens.ShouldBe(NoParent(whole.Rows).Tokens);
        NoParent(view.Rows).Tokens!.ChildSum!.Value.ShouldBeGreaterThanOrEqualTo(3_000);
    }

    [Test]
    public async Task Tree_WhenStoriesHaveNoParent_ShouldAddThemUpInTheirGroup()
    {
        await using var connection = await ProjectAsync("tokens");
        await AddAsync(connection, "story");
        var before = NoParent((await Api.GetBacklogAsync($"{Backlog}?mode=tree")).Rows).Tokens!;

        await AddAsync(connection, "story", estimate: 50_000);
        await AddAsync(connection, "bug", estimate: 100_000, state: "Closed");
        await AddAsync(connection, "story");
        var row = NoParent((await Api.GetBacklogAsync($"{Backlog}?mode=tree")).Rows);

        row.Tokens.ShouldBe(new TokenEstimateDto(null, (before.ChildSum ?? 0) + 150_000, before.Left + 50_000, before.Unestimated + 1, false));
        row.ChildPoints.ShouldBeNull();
    }

    [Test]
    public async Task Levels_WhenOwnEstimateIsWellUnderItsChildren_ShouldWarn()
    {
        await using var connection = await ProjectAsync("tokens");
        var epic = await AddAsync(connection, "epic", estimate: 100_000);
        var feature = await AddAsync(connection, "feature", epic, 100_000);
        await AddAsync(connection, "story", feature, 100_000);
        await AddAsync(connection, "story", feature, 50_000);
        // Points that would warn: 5 under each parent's 1.
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 1 WHERE id = ANY(@ids)", new { ids = new[] { epic, feature } });
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 5 WHERE parent_id = @feature", new { feature });
        var over = new TokenEstimateDto(100_000, 150_000, 100_000, 0, true);

        var features = await Api.GetBacklogAsync($"{Levels}/features");
        var tree = await Api.GetBacklogAsync($"{Levels}/features?mode=tree");
        var epics = await Api.GetBacklogAsync($"{Levels}/epics");

        Row(features.Rows, feature).Tokens.ShouldBe(over);
        Row(features.Rows, feature).SumWarn.ShouldBeFalse();
        Row(features.Rows, feature).Points.ShouldBeNull();
        Row(features.Rows, feature).ChildPoints.ShouldBeNull();
        Row(tree.Rows, feature).Tokens.ShouldBe(over);
        // The Epic sums its Feature's own estimate, not the stories under it.
        Row(tree.Rows, epic).Tokens.ShouldBe(new TokenEstimateDto(100_000, 100_000, 100_000, 0, false));
        Row(epics.Rows, epic).Tokens.ShouldBe(new TokenEstimateDto(100_000, 100_000, 100_000, 0, false));
        var small = await AddAsync(connection, "epic", estimate: 10_000);
        await AddAsync(connection, "feature", small, 20_000);
        Row((await Api.GetBacklogAsync($"{Levels}/epics")).Rows, small).Tokens.ShouldBe(new TokenEstimateDto(10_000, 20_000, 10_000, 0, true));
    }

    [Test]
    public async Task Levels_WhenFeaturesHaveNoParent_ShouldCountEachOnce()
    {
        await using var connection = await ProjectAsync("tokens");
        await AddAsync(connection, "feature");
        var before = NoParent((await Api.GetBacklogAsync($"{Levels}/features?mode=tree")).Rows).Tokens!;

        var parent = await AddAsync(connection, "feature", estimate: 500_000);
        await AddAsync(connection, "feature", parent, 200_000);
        var row = NoParent((await Api.GetBacklogAsync($"{Levels}/features?mode=tree")).Rows);

        row.Tokens.ShouldBe(new TokenEstimateDto(null, (before.ChildSum ?? 0) + 500_000, before.Left + 500_000, before.Unestimated, false));
    }

    [Test]
    public async Task Levels_WhenARemovedFeatureSitsBetweenTwoWithoutAParent_ShouldCountThePairOnce()
    {
        await using var connection = await ProjectAsync("tokens");
        var (after, once) = await NestedUnderAsync(connection, "Removed");

        after.ShouldBe(once);
    }

    [Test]
    public async Task Levels_WhenATriageFeatureSitsBetweenTwoWithoutAParent_ShouldCountThePairOnce()
    {
        await using var connection = await ProjectAsync("tokens");
        await TriageStateAsync(connection);
        var (after, once) = await NestedUnderAsync(connection, "Triage");

        after.ShouldBe(once);
    }

    [Test]
    public async Task Levels_WhenFeaturesWithoutAParentAreCompletedOrInTriage_ShouldCountOnlyTheCompletedOnes()
    {
        await using var connection = await ProjectAsync("tokens");
        await TriageStateAsync(connection);
        await AddAsync(connection, "feature");
        var before = await NoParentFeatureTokensAsync();

        await AddAsync(connection, "feature", estimate: 30_000, state: "Closed");
        await AddAsync(connection, "feature", estimate: 70_000, state: "Triage");
        var after = await NoParentFeatureTokensAsync();

        after.ShouldBe(new TokenEstimateDto(null, (before.ChildSum ?? 0) + 30_000, before.Left, before.Unestimated, false));
    }

    [Test]
    public async Task Planning_WhenProjectInTokens_ShouldTotalEachSprintWithoutCapacity()
    {
        await using var connection = await ProjectAsync("tokens");
        var sprint25 = SeedIds.Sprints.Sprint25.ToString();
        var before = (await Api.GetBacklogAsync($"{Backlog}?mode=planning")).Sections.Single(s => s.Id == sprint25).Tokens!;
        var open = await AddAsync(connection, "story", estimate: 10_000, sprint: SeedIds.Sprints.Sprint25);
        await AddAsync(connection, "bug", estimate: 20_000, state: "Closed", sprint: SeedIds.Sprints.Sprint25);
        await AddAsync(connection, "action", sprint: SeedIds.Sprints.Sprint25);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 3 WHERE id = @open", new { open });

        var view = await Api.GetBacklogAsync($"{Backlog}?mode=planning");

        var section = view.Sections.Single(s => s.Id == sprint25);
        section.Tokens.ShouldBe(new TokenTotalDto(before.Total + 30_000, before.Left + 10_000, before.Unestimated + 1));
        section.Points.ShouldBe(0m);
        section.Capacity.ShouldBeNull();
        Row(section.Rows, open).Tokens.ShouldBe(new TokenEstimateDto(10_000, null, 10_000, 0, false));
        Row(section.Rows, open).Points.ShouldBeNull();
        view.Sections.ShouldAllBe(s => s.Tokens != null && s.Capacity == null && s.Points == 0);
        var backlog = view.Sections[^1];
        backlog.Tokens!.Total.ShouldBe(backlog.Rows.Sum(row => row.Tokens!.Own ?? row.Tokens.ChildSum ?? 0));
        view.Forecast.ShouldBeNull();
        view.Velocity.ShouldBeNull();
    }

    [Test]
    public async Task List_WhenProjectInPoints_ShouldSendNoTokens()
    {
        await using var connection = await ProjectAsync("points");
        var story = await AddAsync(connection, "story", estimate: 10_000);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 3 WHERE id = @story", new { story });

        var list = await Api.GetBacklogAsync(Backlog);
        var planning = await Api.GetBacklogAsync($"{Backlog}?mode=planning");

        Row(list.Rows, story).Tokens.ShouldBeNull();
        Row(list.Rows, story).Points.ShouldBe(3m);
        planning.Sections.ShouldAllBe(s => s.Tokens == null);
        planning.Sections.Single(s => s.Id == SeedIds.Sprints.Sprint25.ToString()).Capacity.ShouldBe(22m);
        planning.Forecast.ShouldNotBeNull();
    }

    // A Feature of 500k, one in the given state under it, and one of 200k under that: the top one's sum already holds the lowest.
    private async Task<(TokenEstimateDto After, TokenEstimateDto Once)> NestedUnderAsync(NpgsqlConnection connection, string middleState)
    {
        await AddAsync(connection, "feature");
        var before = await NoParentFeatureTokensAsync();

        var top = await AddAsync(connection, "feature", estimate: 500_000);
        var middle = await AddAsync(connection, "feature", top, state: middleState);
        await AddAsync(connection, "feature", middle, 200_000);
        var after = await NoParentFeatureTokensAsync();

        return (after, new TokenEstimateDto(null, (before.ChildSum ?? 0) + 500_000, before.Left + 500_000, before.Unestimated, false));
    }

    private async Task<TokenEstimateDto> NoParentFeatureTokensAsync() =>
        NoParent((await Api.GetBacklogAsync($"{Levels}/features?mode=tree")).Rows).Tokens!;

    // An intake state for Features, which the seed does not have. The tests share the database, so it is added once.
    private static Task TriageStateAsync(NpgsqlConnection connection) => connection.ExecuteAsync(
        """
        INSERT INTO state (id, project_id, type, name, category, sort_order, is_intake)
        SELECT gen_random_uuid(), @id, 'feature', 'Triage', 'proposed', 1000, true
        WHERE NOT EXISTS (SELECT 1 FROM state WHERE project_id = @id AND type = 'feature' AND name = 'Triage')
        """,
        new { id = SeedIds.Projects.Ship });

    private static BacklogRowDto Row(IEnumerable<BacklogRowDto> rows, Guid id) => rows.Single(row => row.Id == id);

    private static BacklogRowDto NoParent(IEnumerable<BacklogRowDto> rows) => rows.Single(row => row.Kind == BacklogRowKind.NoParentGroup);

    private async Task<NpgsqlConnection> ProjectAsync(string unit)
    {
        var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        return connection;
    }

    private static async Task<Guid> AddAsync(
        NpgsqlConnection connection, string type, Guid? parent = null, long? estimate = null, string? state = null, Guid? sprint = null)
    {
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }

        if (state is not null)
        {
            builder.WithStateNamed(state);
        }

        if (sprint is { } sprintId)
        {
            builder.WithSprint(sprintId);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { estimate, id });
        return id;
    }
}
