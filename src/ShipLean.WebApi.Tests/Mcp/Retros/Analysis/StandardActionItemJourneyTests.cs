using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.Retros;

namespace ShipLean.WebApi.Tests.Mcp.Retros.Analysis;

// An analysis of one project's Feature puts its action items on another project's backlog, through the MCP tools only.
// Each test has two projects and a Feature of its own.
[TestFixture]
public partial class StandardActionItemJourneyTests : McpFixture
{
    private const string PatternRef = "render-function-in-mount";
    private const string FixTitle = "Fail the check before the commit";

    protected override bool WithProbeTools => false;

    [Test]
    public async Task Journey_WhenActionsGoToAnotherProject_ShouldMakeItemsYouCanWorkFrom()
    {
        var world = await ArrangeAsync();
        var exported = await ExportAsync(world);
        Ids(exported).ShouldBe(world.Points, ignoreOrder: true);

        var preview = await RecordAsync(world, Fix(world, null), null);
        var applied = await RecordAsync(world, Fix(world, null), preview.GetProperty("plan").GetString());

        var line = preview.GetProperty("would_create").EnumerateArray().Single();
        var key = applied.GetProperty("created").EnumerateArray().Single().GetString()!;
        key.ShouldStartWith(world.BacklogKey + "-");
        applied.GetProperty("actions_project").GetString().ShouldBe(world.BacklogKey);

        var item = await ItemAsync(key);
        var description = item.GetProperty("description").GetString()!;
        Headings(description).ShouldBe(["## Problem", "## What it looks like", "## Options", "## Questions to settle", "## Retro evidence"]);
        description.ShouldBe(line.GetProperty("description").GetString());
        Criteria(item).ShouldBe(["A late check is not possible", "The failure names the file"]);
        Strings(line.GetProperty("acceptance_criteria")).ShouldBe(Criteria(item));
        var question = item.GetProperty("questions").EnumerateArray().Single();
        item.GetProperty("open_questions").GetInt32().ShouldBe(1);
        question.GetProperty("state").GetString().ShouldBe("open");
        question.GetProperty("text").GetString().ShouldBe("Which option should this action item take? Recommended: A lint rule.");
        line.GetProperty("question").GetProperty("text").GetString().ShouldBe(question.GetProperty("text").GetString());
        Strings(line.GetProperty("question").GetProperty("options")).ShouldBe(["A lint rule", "A line in the guide"]);
        // get_work_item leaves a question's options out, so they are read from the row.
        (await QuestionOptionsAsync(key)).ShouldBe(["A lint rule", "A line in the guide"]);

        var again = await ExportAsync(world);
        Ids(again).ShouldBeEmpty();
        var open = again.GetProperty("open_actions").EnumerateArray().Single();
        open.GetProperty("key").GetString().ShouldBe(key);
        open.GetProperty("point_count").GetInt32().ShouldBe(2);

        var analysis = await CallAsync(ReadOnly, "get_retro_analysis", new { project = world.SourceKey, id = applied.GetProperty("analysis_id").GetGuid() });
        var fix = analysis.GetProperty("patterns").EnumerateArray().Single().GetProperty("fixes").EnumerateArray().Single();
        fix.GetProperty("action").GetProperty("key").GetString().ShouldBe(key);
    }

    [Test]
    public async Task Journey_WhenExistingWasMadeByHand_ShouldAddEvidenceToIt()
    {
        var world = await ArrangeAsync();
        var captured = await CallAsync(ReadWrite, "capture_work", new
        {
            project = world.BacklogKey,
            items = new[] { new { type = "action", title = "Made by hand", description = "What a person wrote." } },
        });
        var key = captured.GetProperty("items").EnumerateArray().Single().GetProperty("key").GetString()!;
        var before = await ItemAsync(key);

        var preview = await RecordAsync(world, Fix(world, key), null);
        var applied = await RecordAsync(world, Fix(world, key), preview.GetProperty("plan").GetString());

        preview.GetProperty("would_create").GetArrayLength().ShouldBe(0);
        var comment = preview.GetProperty("would_add").EnumerateArray().Single().GetProperty("comment").GetString()!;
        comment.ShouldStartWith($"More evidence from a retro analysis for: {FixTitle}");
        applied.GetProperty("created").GetArrayLength().ShouldBe(0);
        var item = await ItemAsync(key);
        item.GetProperty("description").GetString().ShouldBe("What a person wrote.");
        Criteria(item).ShouldBe(Criteria(before));
        item.GetProperty("priority").GetInt32().ShouldBe(before.GetProperty("priority").GetInt32());
        Strings(item.GetProperty("tags")).ShouldBe(Strings(before.GetProperty("tags")));
        item.GetProperty("comments").EnumerateArray().Single().GetProperty("body").GetString().ShouldBe(comment);
        item.GetProperty("questions").GetArrayLength().ShouldBe(0);

        var listed = await CallAsync(ReadOnly, "list_retrospectives", new { project = world.SourceKey, feature = world.FeatureKey });
        var points = listed.GetProperty("points").EnumerateArray().ToList();
        points.Select(point => point.GetProperty("id").GetGuid()).ShouldBe(world.Points, ignoreOrder: true);
        points.ShouldAllBe(point => point.GetProperty("action").GetProperty("key").GetString() == key);
        var open = (await ExportAsync(world)).GetProperty("open_actions").EnumerateArray().Single();
        open.GetProperty("key").GetString().ShouldBe(key);
        open.GetProperty("point_count").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task Journey_WhenTheGuidesWorkedExampleIsSent_ShouldBeAccepted()
    {
        var world = await ArrangeAsync();
        var guide = await CallAsync(ReadOnly, "planning_guide", new { project = world.SourceKey, part = "retro_analysis" });
        var example = WorkedExample().Match(guide.GetProperty("markdown").GetString()!);
        example.Success.ShouldBeTrue();
        var json = example.Groups["json"].Value
            .Replace("00000000-0000-0000-0000-000000000001", world.Points[0].ToString(), StringComparison.Ordinal)
            .Replace("00000000-0000-0000-0000-000000000002", world.Points[1].ToString(), StringComparison.Ordinal);

        var preview = await RecordAsync(world, JsonSerializer.Deserialize<JsonElement>(json), null);

        var line = preview.GetProperty("would_create").EnumerateArray().Single();
        line.GetProperty("title").GetString().ShouldBe("Fail a spec that passes a function to mount()");
        line.GetProperty("question").GetProperty("text").GetString().ShouldBe("Which option should this action item take? Recommended: A lint rule.");
    }

    // A source project with a Feature whose story has two undecided points, and an empty backlog project. Joel is in both.
    private async Task<World> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var (source, sourceKey) = await CrossProjectArrangement.ProjectAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        var (_, backlogKey) = await CrossProjectArrangement.ProjectAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        var feature = await new WorkItemBuilder(source.Id).WithType("feature").WithTitle("Journey feature").InsertAsync(connection);
        var story = await new WorkItemBuilder(source.Id).WithType("story").WithParent(feature).InsertAsync(connection);
        var featureKey = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature });
        var seed = new RetroSeed(connection, source.Id);
        var retro = await seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, WorkItemId: story, AgentName: "journey-agent"));
        Guid[] points =
        [
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, "The check ran after the merge")),
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.NotInPlan, "The check ran after the review")),
        ];
        return new World(sourceKey, backlogKey, featureKey, points);
    }

    private static object Fix(World world, string? existing) => new
    {
        pattern_ref = PatternRef,
        title = FixTitle,
        fix_type = "analyzer",
        enforcement = "notCaught",
        reason = "Nothing checks it.",
        existing,
        problem = "The check runs late, so a mistake is found after it is shared.",
        examples = new[] { new { point = world.Points[0], text = "A merge had to be undone." }, new { point = world.Points[1], text = "A review found it by eye." } },
        options = new[]
        {
            new { name = "A lint rule", description = "Fails before the commit.", recommended = true },
            new { name = "A line in the guide", description = "Nothing fails.", recommended = false },
        },
        questions = new[] { "Do old files change too?" },
        acceptance_criteria = new[] { "A late check is not possible", "The failure names the file" },
    };

    private Task<JsonElement> ExportAsync(World world)
        => CallAsync(ReadOnly, "export_retro_points", new { project = world.SourceKey, feature = world.FeatureKey });

    private Task<JsonElement> RecordAsync(World world, object fix, string? plan)
        => CallAsync(plan is null ? ReadOnly : ReadWritePlan, "record_retro_analysis", new
        {
            project = world.SourceKey,
            actions_project = world.BacklogKey,
            feature = world.FeatureKey,
            embedding_model = "e5-journey",
            report_markdown = "# Journey report",
            points = world.Points.Select(id => new { id, outcome = "clustered", generic = "Run the check before the step it guards." }).ToArray(),
            patterns = new[] { new { @ref = PatternRef, kind = "problem", title = "Checks run too late", lesson = "Run the check first.", asks = new[] { "Move the check" }, point_ids = world.Points } },
            fixes = new[] { fix },
            plan,
        });

    private Task<JsonElement> ItemAsync(string key) => CallAsync(ReadOnly, "get_work_item", new { key });

    private async Task<JsonElement> CallAsync(string[] scopes, string tool, object arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, scopes), tool, JsonSerializer.Serialize(arguments));
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private async Task<string[]> QuestionOptionsAsync(string key)
    {
        await using var connection = await OpenDatabaseAsync();
        var options = await connection.QuerySingleAsync<string>(
            "SELECT q.options::text FROM question q JOIN work_item w ON w.id = q.work_item_id WHERE w.key = @key", new { key });
        return JsonSerializer.Deserialize<string[]>(options)!;
    }

    private static Guid[] Ids(JsonElement export) => [.. export.GetProperty("points").EnumerateArray().Select(point => point.GetProperty("id").GetGuid())];

    private static string[] Headings(string description) => [.. description.Split('\n').Where(line => line.StartsWith("## ", StringComparison.Ordinal))];

    private static string[] Criteria(JsonElement item) => [.. item.GetProperty("acceptance_criteria").EnumerateArray().Select(criterion => criterion.GetProperty("text").GetString()!)];

    private static string[] Strings(JsonElement array) => [.. array.EnumerateArray().Select(value => value.GetString()!)];

    [GeneratedRegex(@"#### Worked example.*?```json\s*(?<json>.*?)```", RegexOptions.Singleline)]
    private static partial Regex WorkedExample();

    private sealed record World(string SourceKey, string BacklogKey, string FeatureKey, Guid[] Points);
}
