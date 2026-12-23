using System.Text.Json;
using Dapper;
using ModelContextProtocol.Client;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Retros;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;
using ShipLean.TestSupport.Retros;

namespace ShipLean.AcceptanceTests.Lanes.Retros.Journeys;

// An agent's analysis of one project's Feature puts an action item on another project's backlog. A person in both projects
// follows a quoted point back to where it was written; a person only in the backlog's project is told the points are hidden.
[TestFixture]
public class CrossProjectActionJourneyTests : SeededAcceptanceTest
{
    private const string FirstPoint = "The check ran after the merge";
    private const string SecondPoint = "The check ran after the review";
    private static readonly HashSet<string> Scopes = ["shiplean:read", "shiplean:write", "shiplean:plan"];
    private static int _keys;

    [Test]
    public async Task ActionPage_WhenPointsAreFromAnotherProject_ShouldLinkBackToThem()
    {
        var world = await ArrangeAsync();
        var why = new ActionWhyPart(Page);
        await Page.GotoAsync(Links.WorkItem(world.BacklogKey, world.ActionKey));
        await Expect(why.PointOf(FirstPoint)).ToBeVisibleAsync();

        await why.LinkOf(FirstPoint).ClickAsync();

        await Expect(Page).ToHaveURLAsync(Links.Absolute(BaseUrl, Links.RetroItem(world.SourceKey, world.StoryKey, ("point", world.FirstPointId.ToString()))));
        var note = new RetroItemPage(Page).Board.NoteOf(FirstPoint);
        await Expect(note.Root).ToHaveAttributeAsync("data-highlighted", "true");
    }

    [Test]
    public async Task ActionPage_WhenViewerIsNotInThatProject_ShouldSayPointsAreHidden()
    {
        var world = await ArrangeAsync();
        var why = new ActionWhyPart(Page);
        var address = Links.WorkItem(world.BacklogKey, world.ActionKey);
        // A member of both projects reads the two points here, so their absence below is the access rule's doing.
        await Page.GotoAsync(address);
        await Expect(why.PointOf(FirstPoint)).ToBeVisibleAsync();
        await Expect(why.PointOf(SecondPoint)).ToBeVisibleAsync();
        await SignInAsync(TestUser.Priya.Email!, TestUser.Priya.Password!);

        await Page.GotoAsync(address);

        await Expect(why.Hidden).ToHaveTextAsync("2 more points are in a project you're not in.");
        var html = await Page.ContentAsync();
        html.ShouldNotContain(FirstPoint);
        html.ShouldNotContain(SecondPoint);
        await Expect(why.Points).ToHaveCountAsync(0);
    }

    // Two new projects: Joel is in both, Priya only in the backlog's. The action item is made as an agent makes it, over MCP.
    private async Task<World> ArrangeAsync()
    {
        var source = await CreateProjectAsync();
        var backlog = await CreateProjectAsync(TestUser.Priya.Email!);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var feature = await new WorkItemBuilder(source.Id).WithType("feature").WithTitle("Journey feature").InsertAsync(connection);
        var story = await new WorkItemBuilder(source.Id).WithType("story").WithTitle("Journey story").WithParent(feature).InsertAsync(connection);
        var seed = new RetroSeed(connection, source.Id);
        var retro = await seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, WorkItemId: story, AgentName: "journey-agent"));
        Guid[] points =
        [
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, FirstPoint)),
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, SecondPoint)),
        ];
        var featureKey = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature });
        var storyKey = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @story", new { story });
        return new World(source.Key, backlog.Key, storyKey, points[0], await RecordAsync(source.Key, backlog.Key, featureKey, points));
    }

    private async Task<(Guid Id, string Key)> CreateProjectAsync(params string[] members)
    {
        var number = Interlocked.Increment(ref _keys);
        var key = $"QJ{(char)('A' + number)}";
        var response = await Page.APIRequest.PostAsync("/api/projects", new()
        {
            DataObject = new { name = $"Journey {key}", key, memberEmails = members, workingDays = new[] { 1, 2, 3, 4, 5 } },
            Headers = new Dictionary<string, string> { [ClientHeader.Name] = "acceptance-test" },
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        return ((await response.JsonAsync())!.Value.GetProperty("id").GetGuid(), key);
    }

    // Previews and applies the analysis of the source Feature, and returns the key of the action item it made.
    private async Task<string> RecordAsync(string sourceKey, string backlogKey, string featureKey, Guid[] points)
    {
        await using var mcp = await McpTestClient.ConnectAsync(new Uri($"{BaseUrl}/mcp"), await Host.IssueAgentToken(TestUser.Joel, Scopes, "Analyst"));
        var arguments = new Dictionary<string, object?>
        {
            ["project"] = sourceKey,
            ["actions_project"] = backlogKey,
            ["feature"] = featureKey,
            ["embedding_model"] = "e5-journey",
            ["report_markdown"] = "# Journey report",
            ["points"] = points.Select(id => new { id, outcome = "clustered", generic = "Run the check before the step it guards." }).ToArray(),
            ["patterns"] = new[] { new { @ref = "p1", kind = "problem", title = "Checks run too late", lesson = "Run the check first.", asks = new[] { "Move the check" }, point_ids = points } },
            ["fixes"] = new[]
            {
                new
                {
                    pattern_ref = "p1",
                    title = "Fail the check before the commit",
                    fix_type = "analyzer",
                    enforcement = "notCaught",
                    reason = "Nothing checks it.",
                    problem = "A mistake is found after it is shared.",
                    examples = new[] { new { point = points[0], text = "A merge had to be undone." }, new { point = points[1], text = "A reviewer found it by eye." } },
                    options = new[]
                    {
                        new { name = "A lint rule", description = "Fails before the commit.", recommended = true },
                        new { name = "A line in the guide", description = "Nothing fails.", recommended = false },
                    },
                    acceptance_criteria = new[] { "A late check is not possible" },
                },
            },
        };
        var preview = await CallAsync(mcp, arguments);
        arguments["plan"] = preview.GetProperty("plan").GetString();
        var applied = await CallAsync(mcp, arguments);
        return applied.GetProperty("created").EnumerateArray().Single().GetString()!;
    }

    private static async Task<JsonElement> CallAsync(McpClient mcp, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync("record_retro_analysis", arguments);
        result.StructuredContent.ShouldNotBeNull();
        result.IsError.ShouldNotBe(true, result.StructuredContent.Value.ToString());
        return result.StructuredContent.Value;
    }

    private sealed record World(string SourceKey, string BacklogKey, string StoryKey, Guid FirstPointId, string ActionKey);
}
