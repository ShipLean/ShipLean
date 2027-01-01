using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Mcp.Orient;
using ShipLean.Application.Features.Search.Ranking;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Search;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Backlog.Stories;
using ShipLean.WebApi.Tests.Boards.View;
using ShipLean.WebApi.Tests.Taskboard;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// Saved filters, lanes and card styles that use Sprint, with sprints on and off. Each test sets the setting and whatever
// board settings it reads, since they share the class's database.
[TestFixture]
public class SprintClausesOffApiTests : ApiFixture
{
    private static readonly string Backlog = $"api/projects/{SeedIds.Projects.Ship}/backlog";

    [Test]
    public async Task Backlog_WhenSprintsOffAndFilterUsesSprint_ShouldIgnoreThatClause()
    {
        var payments = """{"field":"tags","op":"contains","value":"Payments"}""";
        var sprint = SprintIs(SeedIds.Sprints.Sprint25);

        await SprintsAsync(enabled: true);
        var tagOnly = await BacklogKeysAsync(Group("all", payments));
        var narrowed = await BacklogKeysAsync(Group("all", sprint, payments));
        await SprintsAsync(enabled: false);
        var ignored = await BacklogKeysAsync(Group("all", sprint, payments));
        var emptied = await BacklogKeysAsync(Group("all", sprint));
        var unfiltered = (await Api.GetBacklogAsync($"{Backlog}?mode=list")).Rows.Select(r => r.Key).ToList();

        narrowed.Count.ShouldBeLessThan(tagOnly.Count);
        ignored.ShouldBe(tagOnly);
        emptied.ShouldBe(unfiltered);
    }

    [Test]
    public async Task StoriesBoard_WhenSprintsOffAndAskedForASprint_ShouldReturnEveryStory()
    {
        var query = $"?sprint={SeedIds.Sprints.Sprint25}";
        await SprintsAsync(enabled: true);
        var everything = Keys(await Api.BoardAsync(SeedIds.Boards.ShipStories));
        var narrowed = Keys(await Api.BoardAsync(SeedIds.Boards.ShipStories, query));
        await SprintsAsync(enabled: false);
        var asked = await Api.BoardAsync(SeedIds.Boards.ShipStories, query);

        narrowed.Count.ShouldBeLessThan(everything.Count);
        Keys(asked).ShouldBe(everything, ignoreOrder: true);
        asked.Columns.Sum(c => c.HiddenCount).ShouldBe(0);
    }

    [Test]
    public async Task SwimlaneRule_WhenOnlySprintClauses_ShouldMatchNothing()
    {
        await LanesAsync(Lane("lane-sprint", "any", SprintIs(SeedIds.Sprints.Sprint25), """{"field":"sprint","op":"isEmpty","value":null}"""));

        await SprintsAsync(enabled: true);
        var on = (await Api.BoardAsync(SeedIds.Boards.ShipStories)).Lane("lane-sprint");
        await SprintsAsync(enabled: false);
        var off = (await Api.BoardAsync(SeedIds.Boards.ShipStories)).Lane("lane-sprint");

        on.CardCount.ShouldBeGreaterThan(0);
        off.CardCount.ShouldBe(0);
        off.AcceptsDrops.ShouldBeFalse();
    }

    [Test]
    public async Task SwimlaneText_WhenSprintsOff_ShouldDescribeOnlyTheAppliedClauses()
    {
        var sprint = SprintIs(SeedIds.Sprints.Sprint24);
        const string priority = """{"field":"priority","op":"=","value":1}""";
        await LanesAsync($"{Lane("lane-mixed", "all", sprint, priority)},{Lane("lane-sprint", "all", sprint)}");
        async Task<(string? Mixed, string? Only)> TextsAsync()
        {
            var board = await Api.BoardAsync(SeedIds.Boards.ShipStories);
            return (board.Lane("lane-mixed").CriteriaText, board.Lane("lane-sprint").CriteriaText);
        }

        await SprintsAsync(enabled: true);
        var on = await TextsAsync();
        await SprintsAsync(enabled: false);
        var off = await TextsAsync();

        on.ShouldBe(("Sprint = Sprint 24 and Priority = 1", "Sprint = Sprint 24"));
        off.ShouldBe(("Priority = 1", null));
    }

    [Test]
    public async Task StyleRule_WhenOnlySprintClauses_ShouldMatchNothing()
    {
        await StylesAsync(
            SeedIds.Boards.ShipStories,
            Rule("only-sprint", """{"field":"sprint","op":"isNotEmpty","value":null}"""),
            Rule("mixed", SprintIs(Guid.NewGuid()), """{"field":"type","op":"=","value":"story"}"""));

        await SprintsAsync(enabled: true);
        var on = (await Api.BoardAsync(SeedIds.Boards.ShipStories)).Cards().Select(c => c.StyleRuleId).ToList();
        await SprintsAsync(enabled: false);
        var off = (await Api.BoardAsync(SeedIds.Boards.ShipStories)).Cards().Select(c => c.StyleRuleId).ToList();

        on.ShouldContain("only-sprint");
        on.ShouldNotContain("mixed");
        off.ShouldNotContain("only-sprint");
        off.ShouldContain("mixed");
    }

    [Test]
    public async Task TaskCardStyle_WhenSprintsOff_ShouldSkipASprintOnlyRuleAndApplyTheRest()
    {
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Styled").InsertAsync(connection);
        var story = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").WithTitle("Story").WithParent(feature).InsertAsync(connection);
        var task = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").WithTitle("Task").WithParent(story).InsertAsync(connection);
        var key = await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature });
        await StylesAsync(
            SeedIds.Boards.ShipTaskboard,
            Rule("only-sprint", """{"field":"sprint","op":"isEmpty","value":null}"""),
            Rule("mixed", SprintIs(Guid.NewGuid()), """{"field":"type","op":"=","value":"task"}"""));
        async Task<string?> RuleOfTaskAsync()
        {
            var view = await Api.GetAsync<FeatureBoardViewDto>($"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{key}/feature-board");
            return view.Rows.SelectMany(r => r.Cells).SelectMany(c => c.Tasks).Single(t => t.Id == task).StyleRuleId;
        }

        await SprintsAsync(enabled: true);
        var on = await RuleOfTaskAsync();
        await SprintsAsync(enabled: false);
        var off = await RuleOfTaskAsync();

        on.ShouldBe("only-sprint");
        off.ShouldBe("mixed");
    }

    [Test]
    public async Task LaneDrop_WhenSprintsOff_ShouldKeepTheSprint()
    {
        await LanesAsync(Lane("lane-mixed", "all", SprintIs(SeedIds.Sprints.Sprint24), """{"field":"priority","op":"=","value":1}"""));
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "UPDATE work_item SET sprint_id = @sprint, priority = 3 WHERE id = @id",
                new { sprint = SeedIds.Sprints.Sprint25, id = SeedIds.WorkItems.Ship147 });
        }

        await SprintsAsync(enabled: false);
        (await DropAsync("lane-mixed")).ShouldBe(HttpStatusCode.OK);
        var entered = await SprintAndPriorityAsync();
        (await DropAsync("lane-default")).ShouldBe(HttpStatusCode.OK);
        var left = await SprintAndPriorityAsync();

        entered.ShouldBe((SeedIds.Sprints.Sprint25, 1));
        left.ShouldBe((SeedIds.Sprints.Sprint25, 2));
    }

    [Test]
    public async Task Search_WhenOneOfTwoProjectsHasSprintsOff_ShouldIgnoreTheClauseOnlyThere()
    {
        await using var connection = await OpenDatabaseAsync();
        var off = await IndexedItemAsync(connection, SeedIds.Projects.Ship);
        var on = await IndexedItemAsync(connection, SeedIds.Projects.Pay);
        var criteria = new CriteriaJson(CriteriaMatch.All, [new CriteriaClause(FieldIds.Sprint, CriteriaOp.Equal, JsonSerializer.SerializeToElement(Guid.NewGuid()))]);
        await SprintsAsync(enabled: false);

        using var scope = Host.Services.CreateScope();
        var lexical = scope.ServiceProvider.GetServices<IItemCandidates>().Single(c => c.Leg == CandidateLeg.Lexical);
        var found = await lexical.ListsAsync(new CandidateQuery("zzsprintless", [SeedIds.Projects.Ship, SeedIds.Projects.Pay], null, null, false, false, criteria, null));

        var ids = found.Lists.SelectMany(l => l.Hits).Select(h => h.WorkItemId).ToList();
        ids.ShouldContain(off);
        ids.ShouldNotContain(on);
    }

    [Test]
    public async Task AgentSearch_WhenSprintsOffAndAskedForASprint_ShouldIgnoreIt()
    {
        var reads = Host.Services.GetRequiredService<OrientReads>();
        var filter = new SearchFilter(SeedIds.Projects.Ship, [], Sprint: Guid.NewGuid());

        await SprintsAsync(enabled: true);
        var on = await reads.SearchAsync(filter);
        await SprintsAsync(enabled: false);
        var off = await reads.SearchAsync(filter);

        on.Hits.ShouldBeEmpty();
        off.Hits.ShouldNotBeEmpty();
    }

    private static string SprintIs(Guid sprint) => $$"""{"field":"sprint","op":"=","value":"{{sprint}}"}""";

    private static string Group(string match, params string[] clauses) => $$"""{"match":"{{match}}","clauses":[{{string.Join(',', clauses)}}]}""";

    private static string Lane(string id, string match, params string[] clauses)
        => $$"""{"id":"{{id}}","name":"{{id}}","colour":null,"kind":"criteria","criteria":{{Group(match, clauses)}}}""";

    private static string Rule(string id, params string[] clauses)
        => $$"""{"id":"{{id}}","name":"{{id}}","enabled":true,"colour":"danger","bold":false,"italic":false,"underline":false,"criteria":{{Group("all", clauses)}}}""";

    private static List<string> Keys(BoardViewDto board) => [.. board.Cards().Select(c => c.Key)];

    private static async Task<Guid> IndexedItemAsync(NpgsqlConnection connection, Guid project)
    {
        const string title = "zzsprintless";
        var id = await new WorkItemBuilder(project).WithType("story").WithTitle(title).InsertAsync(connection);
        await new SearchDocBuilder(project, SearchSourceKind.Item, id, SearchField.Title, title).WithWorkItem(id).InsertAsync(connection);
        return id;
    }

    private async Task SprintsAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @enabled WHERE id = @id", new { enabled, id = SeedIds.Projects.Ship });
    }

    private async Task<List<string>> BacklogKeysAsync(string filter)
        => [.. (await Api.GetBacklogAsync($"{Backlog}?mode=list&filter={Uri.EscapeDataString(filter)}")).Rows.Select(r => r.Key)];

    // The lane comes first; the default lane stays, under a known id.
    private async Task LanesAsync(string lane)
    {
        await using var connection = await OpenDatabaseAsync();
        const string fallback = """{"id":"lane-default","name":"Everything else","colour":null,"kind":"default","criteria":null}""";
        await connection.ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{swimlanes}', @lanes::jsonb) WHERE id = @id",
            new { lanes = $"[{lane},{fallback}]", id = SeedIds.Boards.ShipStories });
    }

    private async Task StylesAsync(Guid board, params string[] rules)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{styleRules}', @rules::jsonb) WHERE id = @id",
            new { rules = $"[{string.Join(',', rules)}]", id = board });
    }

    private async Task<HttpStatusCode> DropAsync(string lane)
    {
        await using var connection = await OpenDatabaseAsync();
        var revision = await connection.ExecuteScalarAsync<int>("SELECT revision FROM work_item WHERE id = @id", new { id = SeedIds.WorkItems.Ship147 });
        using var response = await Api.PostJsonAsync(
            $"api/boards/{SeedIds.Boards.ShipStories}/moves",
            new { itemId = SeedIds.WorkItems.Ship147, expectedRevision = revision, columnId = "col-ready", done = false, laneId = lane });
        return response.StatusCode;
    }

    private async Task<(Guid? Sprint, int Priority)> SprintAndPriorityAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(Guid?, int)>(
            "SELECT sprint_id, priority::int FROM work_item WHERE id = @id", new { id = SeedIds.WorkItems.Ship147 });
    }
}
