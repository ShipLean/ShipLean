using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan's task sizes in both units: what is stored, what the preview says and what the brief then names.
[TestFixture]
public class CapturePlanTokenTests : McpFixture
{
    private readonly StubContextActuals _actuals = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<IContextActuals>(_actuals);
    };

    [SetUp]
    public void Reset()
    {
        _actuals.Medians = new Dictionary<string, RoleMedian>();
        Host.ActAs(SeedIds.Users.Joel);
    }

    private async Task UseAsync(string unit)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
    }

    private static JsonObject Sized(string title, string model, Action<JsonObject> size)
    {
        var task = new JsonObject { ["title"] = title, ["brief"] = "Do it.", ["model"] = model };
        size(task);
        return task;
    }

    private static void Set(JsonObject task, params (string Name, JsonNode Value)[] values)
    {
        foreach (var (name, value) in values)
        {
            task[name] = value;
        }
    }

    private static JsonObject Story(string title, string wave, params JsonObject[] tasks)
        => new() { ["title"] = title, ["wave"] = wave, ["tasks"] = new JsonArray([.. tasks]) };

    private static JsonObject Plan(string feature, params JsonObject[] stories) => new()
    {
        ["project"] = "SHIP",
        ["feature"] = new JsonObject { ["title"] = feature, ["measure"] = PlanFixture.FeatureEditor.Arguments()["feature"]!["measure"]!.DeepClone() },
        ["shared_branch"] = "feat/sizes",
        ["common_brief"] = "Common.",
        ["stories"] = new JsonArray([.. stories]),
    };

    // One task per way of sending a size; the first carries points too.
    private static JsonObject Sizes(string feature) => Plan(feature,
        Story("First", "1",
            Sized("By context", "mid", t => Set(t, ("context_k", 60), ("points", 3))),
            Sized("By estimate", "mid", t => t["estimate"] = "45k")),
        Story("Second", "2", Sized("Both alike", "low", t => Set(t, ("context_k", 120), ("estimate", "120000")))));

    private async Task<McpReply> PreviewAsync(JsonObject arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());

    // Previews, applies, and returns the preview with the task keys in the order they were sent.
    private async Task<(JsonElement Preview, List<string> Stories, List<string> Tasks)> CaptureAsync(JsonObject arguments)
    {
        var preview = await PreviewAsync(arguments);
        preview.IsToolError().ShouldBeFalse(preview.Body);
        var apply = (JsonObject)arguments.DeepClone();
        apply["plan"] = preview.Structured().GetProperty("plan").GetString();
        var applied = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "capture_plan", apply.ToJsonString());
        applied.IsToolError().ShouldBeFalse(applied.Body);
        var stories = applied.Structured().GetProperty("stories").EnumerateArray().ToList();
        return (
            preview.Structured(),
            [.. stories.Select(story => story.GetProperty("key").GetString()!)],
            [.. stories.SelectMany(story => story.GetProperty("tasks").EnumerateArray()).Select(task => task.GetProperty("key").GetString()!)]);
    }

    private async Task<List<(long? Estimate, decimal? Points, string[] Tags)>> StoredAsync(IEnumerable<string> keys)
    {
        await using var connection = await OpenDatabaseAsync();
        var stored = new List<(long?, decimal?, string[])>();
        foreach (var key in keys)
        {
            stored.Add(await connection.QuerySingleAsync<(long?, decimal?, string[])>("SELECT estimate_tokens, story_points, tags FROM work_item WHERE key = @key", new { key }));
        }
        return stored;
    }

    private static List<(string? Field, string? Message)> Warnings(JsonElement preview)
        => [.. preview.GetProperty("warnings").EnumerateArray().Select(w => (w.GetProperty("field").GetString(), w.GetProperty("message").GetString()))];

    [Test]
    public async Task Capture_WhenProjectInTokens_ShouldStoreContextAsEstimateWithoutATag()
    {
        await UseAsync("tokens");

        var (preview, _, tasks) = await CaptureAsync(Sizes("Tokens"));

        var stored = await StoredAsync(tasks);
        stored.Select(s => s.Estimate).ShouldBe([60_000L, 45_000L, 120_000L]);
        stored.Select(s => s.Points).ShouldBe([null, null, null]);
        stored.SelectMany(s => s.Tags).ShouldNotContain(tag => tag.StartsWith("ctx:", StringComparison.Ordinal));
        stored[0].Tags.ShouldContain("model:mid");
        Warnings(preview).ShouldBe(
        [
            ("stories[1].tasks[0].context_k", "120k is over 100k; consider splitting the task."),
            ("stories[0].tasks[0].points", "This project estimates in tokens, so points are left out."),
        ]);
    }

    [Test]
    public async Task Capture_WhenProjectInPoints_ShouldKeepTheContextTag()
    {
        await UseAsync("points");

        var (_, _, tasks) = await CaptureAsync(Sizes("Points"));

        var stored = await StoredAsync(tasks);
        stored.Select(s => s.Tags.Single(tag => tag.StartsWith("ctx:", StringComparison.Ordinal))).ShouldBe(["ctx:60k", "ctx:45k", "ctx:120k"]);
        stored.Select(s => s.Estimate).ShouldBe([null, null, null]);
        stored.Select(s => s.Points).ShouldBe([3m, null, null]);
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task Capture_WhenEstimateAndContextDiffer_ShouldRefuse(string unit)
    {
        await UseAsync(unit);

        var reply = await PreviewAsync(Plan("Differs", Story("Only", "1", Sized("Two sizes", "mid", t => Set(t, ("context_k", 60), ("estimate", "70k"))))));

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].estimate");
        error.GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("estimate and context_k are different sizes; send one.");
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task Preview_WhenPlanHasTasks_ShouldTotalStoriesAndFeature(string unit)
    {
        await UseAsync(unit);

        var reply = await PreviewAsync(Sizes("Totals"));
        reply.IsToolError().ShouldBeFalse(reply.Body);
        var preview = reply.Structured();

        preview.GetProperty("stories").EnumerateArray().Select(s => s.GetProperty("estimate").GetProperty("label").GetString())
            .ShouldBe(["Σ105k", "Σ120k"]);
        var total = preview.GetProperty("estimate");
        total.GetProperty("tokens").GetInt64().ShouldBe(225_000);
        total.GetProperty("label").GetString().ShouldBe("Σ225k");
        total.GetProperty("own").GetBoolean().ShouldBeFalse();
        total.GetProperty("unestimated").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task Preview_WhenBudgetIsBelowTheRolesMedian_ShouldWarn()
    {
        await UseAsync("points");
        _actuals.Medians = new Dictionary<string, RoleMedian> { ["mid"] = new(128, 12) };

        var preview = (await PreviewAsync(Plan("Medians", Story("Only", "1",
            Sized("Below", "mid", t => t["context_k"] = 60),
            Sized("At it", "mid", t => t["estimate"] = "128k"),
            Sized("Other role", "low", t => t["context_k"] = 20))))).Structured();

        Warnings(preview).Where(w => w.Message!.StartsWith("Finished", StringComparison.Ordinal)).ShouldBe(
        [
            ("stories[0].tasks[0].context_k", "Finished mid tasks in SHIP used a median of 128k; this task is budgeted at 60k."),
        ]);
        _actuals.AskedFor.ShouldBe(SeedIds.Projects.Ship);
    }

    private static JsonObject Pointed(string feature, double points)
        => Plan(feature, Story("Only", "1", Sized("Pointed", "mid", t => Set(t, ("context_k", 60), ("points", points)))));

    [TestCase(-1)]
    [TestCase(10_000)]
    public async Task Capture_WhenProjectInTokensAndPointsOutOfRange_ShouldOnlyWarn(double points)
    {
        await UseAsync("tokens");

        var (preview, _, tasks) = await CaptureAsync(Pointed("Stray points", points));

        Warnings(preview).ShouldBe([("stories[0].tasks[0].points", "This project estimates in tokens, so points are left out.")]);
        (await StoredAsync(tasks)).Single().Points.ShouldBeNull();
    }

    [TestCase(-1)]
    [TestCase(10_000)]
    public async Task Preview_WhenProjectInPointsAndPointsOutOfRange_ShouldRefuse(double points)
    {
        await UseAsync("points");

        var reply = await PreviewAsync(Pointed("Bad points", points));

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].points");
    }

    [TestCase("points", false, "stories[0]")]
    [TestCase("tokens", false, "stories[0]")]
    [TestCase("points", true, "stories[0].tasks[0]")]
    [TestCase("tokens", true, "stories[0].tasks[0]")]
    public async Task Preview_WhenAStoryOrTaskIsNull_ShouldNameIt(string unit, bool task, string field)
    {
        await UseAsync(unit);
        var plan = Plan("Has a null", Story("Only", "1", Sized("Real", "mid", t => t["context_k"] = 60)));
        var stories = plan["stories"]!.AsArray();
        (task ? stories[0]!["tasks"]!.AsArray() : stories)[0] = null;

        var reply = await PreviewAsync(plan);

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("field").GetString().ShouldBe(field);
    }

    [TestCase("tokens")]
    [TestCase("points")]
    public async Task PlanStatus_WhenPlanWasCapturedInTokens_ShouldReadTheEstimate(string unitWhenRead)
    {
        await UseAsync("tokens");
        var title = $"Read back in {unitWhenRead}";
        await CaptureAsync(Sizes(title));
        await UseAsync(unitWhenRead);
        await using var connection = await OpenDatabaseAsync();
        var feature = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE title = @title", new { title });

        var status = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "plan_status", new JsonObject { ["item"] = feature }.ToJsonString());

        status.IsToolError().ShouldBeFalse(status.Body);
        status.Structured().GetProperty("waves").EnumerateArray().SelectMany(wave => wave.GetProperty("stories").EnumerateArray())
            .SelectMany(story => story.GetProperty("tasks").EnumerateArray()).Select(task => task.GetProperty("context_k").GetInt32())
            .ShouldBe([60, 45, 120]);
    }

    [Test]
    public async Task Capture_WhenProjectInPointsAndEstimateIsBetweenThousands_ShouldRoundTheTag()
    {
        await UseAsync("points");

        var (_, _, tasks) = await CaptureAsync(Plan("Rounded", Story("Only", "1",
            Sized("Down", "mid", t => t["estimate"] = "1499"),
            Sized("Up", "mid", t => t["estimate"] = "1500"))));

        (await StoredAsync(tasks)).Select(s => s.Tags.Single(tag => tag.StartsWith("ctx:", StringComparison.Ordinal)))
            .ShouldBe(["ctx:1k", "ctx:2k"]);
    }

    [Test]
    public async Task Preview_WhenBudgetReadsLikeTheMedian_ShouldWriteItInFull()
    {
        await UseAsync("points");
        _actuals.Medians = new Dictionary<string, RoleMedian> { ["mid"] = new(128, 12) };

        var preview = (await PreviewAsync(Plan("Close", Story("Only", "1", Sized("Just under", "mid", t => t["estimate"] = "127900"))))).Structured();

        Warnings(preview).Select(w => w.Message).ShouldContain("Finished mid tasks in SHIP used a median of 128k; this task is budgeted at 127,900.");
    }

    [Test]
    public async Task Brief_WhenEstimateSet_ShouldNameTheBudget()
    {
        await UseAsync("tokens");
        var (_, stories, tasks) = await CaptureAsync(Sizes("Briefed"));
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var task = await CallToolAsync(token, "get_brief", new JsonObject { ["item"] = tasks[1] }.ToJsonString());
        var story = await CallToolAsync(token, "get_brief", new JsonObject { ["item"] = stories[0] }.ToJsonString());

        task.Body.ShouldContain("Context budget: 45k tokens.");
        story.Body.ShouldContain("| By estimate | mid | 45k |");
    }

    private sealed class StubContextActuals : IContextActuals
    {
        public IReadOnlyDictionary<string, RoleMedian> Medians { get; set; } = new Dictionary<string, RoleMedian>();

        public Guid AskedFor { get; private set; }

        public Task RecordAsync(Guid taskId, ContextReport report, System.Data.Common.DbTransaction transaction, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyDictionary<Guid, ContextReport>> ForAsync(IReadOnlyCollection<Guid> taskIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, ContextReport>>(new Dictionary<Guid, ContextReport>());

        public Task<IReadOnlyDictionary<string, RoleMedian>> MediansAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            AskedFor = projectId;
            return Task.FromResult(Medians);
        }
    }
}
