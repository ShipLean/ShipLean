using System.Text.Json;
using ModelContextProtocol.Client;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// An agent plans, works and learns in tokens over MCP: capture_plan sizes the tasks, report_task says what they really used,
// plan_status sets the two side by side and the next preview warns from them. A points project works as before.
[TestFixture]
public class AgentTokenPlanJourneyTests : SeededAcceptanceTest
{
    private const string Project = "SHIP";

    [Test, Order(1)]
    public async Task Plan_WhenProjectInTokens_ShouldEstimateReportAndCompare()
    {
        await using var mcp = await ConnectAsync();
        await UseUnitAsync(mcp, "tokens");
        var arguments = Plan("Plan in tokens",
            Story("Read side", "1", Sized("Query", 60), Sized("Endpoint", 90)),
            Story("Screen", "2", Sized("Page", 120)));

        var preview = await CallAsync(mcp, "capture_plan", arguments);

        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        var total = preview.GetProperty("estimate");
        total.GetProperty("tokens").GetInt64().ShouldBe(270_000);
        total.GetProperty("label").GetString().ShouldBe("Σ270k");
        Warnings(preview).ShouldBe(["120k is over 100k; consider splitting the task."]);

        var (feature, tasks) = await ApplyAsync(mcp, arguments, preview);
        foreach (var (key, tokens) in tasks.Zip([60_000L, 90_000L, 120_000L]))
        {
            var task = await CallAsync(mcp, "get_work_item", new() { ["key"] = key });
            Tags(task).ShouldContain("model:mid");
            Tags(task).ShouldNotContain(tag => tag.StartsWith("ctx:", StringComparison.Ordinal));
            var estimate = task.GetProperty("estimate");
            estimate.GetProperty("tokens").GetInt64().ShouldBe(tokens);
            estimate.GetProperty("own").GetBoolean().ShouldBeTrue();
        }

        // The Feature has no estimate of its own, so its page shows the sum under it as the empty field's placeholder.
        await Page.GotoAsync(Links.WorkItem(Project, feature));
        var field = Page.GetByTestId(EstimateTestIds.FieldInput);
        await Expect(field).ToHaveAttributeAsync("placeholder", "Σ270k");
        await Expect(field).ToHaveValueAsync("");
        await Expect(Page.GetByTestId(EstimateTestIds.FieldNote)).ToHaveTextAsync("Sum of 2 stories");

        // One task over its estimate, one on it, and one over both its estimate and 100k after a compaction.
        await WorkAsync(mcp, tasks[0], usedK: 90, startK: 41, compactions: 0);
        await WorkAsync(mcp, tasks[1], usedK: 90, startK: 43, compactions: 0);
        await WorkAsync(mcp, tasks[2], usedK: 180, startK: 47, compactions: 1);

        var status = await CallAsync(mcp, "plan_status", new() { ["item"] = feature });
        var rows = StatusTasks(status);
        rows.Select(r => r.GetProperty("key").GetString()).ShouldBe(tasks);
        rows.Select(r => r.GetProperty("estimate_k").GetInt32()).ShouldBe([60, 90, 120]);
        rows.Select(r => r.GetProperty("actual_k").GetInt32()).ShouldBe([90, 90, 180]);
        rows.Select(r => r.GetProperty("actual_start_k").GetInt32()).ShouldBe([41, 43, 47]);
        rows.Select(r => r.GetProperty("actual_measured").GetBoolean()).ShouldBe([true, true, true]);
        rows.Select(r => r.GetProperty("actual_over_estimate").GetDecimal()).ShouldBe([1.5m, 1.0m, 1.5m]);
        var summary = status.GetProperty("estimates");
        summary.GetProperty("measured_tasks").GetInt32().ShouldBe(3);
        summary.GetProperty("median_actual_over_estimate").GetDecimal().ShouldBe(1.5m);
        summary.GetProperty("tasks_over_estimate").GetInt32().ShouldBe(2);
        summary.GetProperty("tasks_over_100k").GetInt32().ShouldBe(1);
        summary.GetProperty("tasks_compacted").GetInt32().ShouldBe(1);
        summary.GetProperty("median_start_k").GetInt32().ShouldBe(43);
    }

    [Test, Order(2)]
    public async Task Plan_WhenTenTasksUsedMoreThanBudgeted_ShouldWarnTheNextPlan()
    {
        await using var mcp = await ConnectAsync();
        await UseUnitAsync(mcp, "tokens");
        var finished = Plan("Ten finished tasks",
            Story("Only", "1", [.. Enumerable.Range(1, 10).Select(n => Sized($"Finished {n}", 90))]));
        var (_, tasks) = await ApplyAsync(mcp, finished, await CallAsync(mcp, "capture_plan", finished));
        foreach (var key in tasks)
        {
            await WorkAsync(mcp, key, usedK: 140, startK: 43, compactions: 0);
        }

        var preview = await CallAsync(mcp, "capture_plan", Plan("The next plan", Story("Only", "1", Sized("Too small", 60))));

        Warnings(preview).ShouldBe(["Finished mid tasks in SHIP used a median of 140k; this task is budgeted at 60k."]);
    }

    [Test, Order(3)]
    public async Task Plan_WhenProjectInPoints_ShouldWorkAsBefore()
    {
        await using var mcp = await ConnectAsync();
        await UseUnitAsync(mcp, "points");
        var sized = Sized("Query", 60);
        sized["points"] = 3;
        var arguments = Plan("Plan in points", Story("Only", "1", sized));

        var (feature, tasks) = await ApplyAsync(mcp, arguments, await CallAsync(mcp, "capture_plan", arguments));

        var task = await CallAsync(mcp, "get_work_item", new() { ["key"] = tasks.Single() });
        Tags(task).ShouldContain("ctx:60k");
        task.GetProperty("points").GetDecimal().ShouldBe(3m);
        NoEstimate(task);
        NoEstimate(await CallAsync(mcp, "get_work_item", new() { ["key"] = feature }));
        var status = await CallAsync(mcp, "plan_status", new() { ["item"] = feature });
        StatusTasks(status).Single().GetProperty("context_k").GetInt32().ShouldBe(60);

        await Page.GotoAsync(Links.WorkItem(Project, feature));
        await Expect(Page.GetByTestId(FeatureTestIds.Strip)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(EstimateTestIds.Field)).ToHaveCountAsync(0);
    }

    private async Task<McpClient> ConnectAsync()
    {
        var token = await Host.IssueAgentToken(TestUser.Joel, new HashSet<string> { "shiplean:read", "shiplean:write", "shiplean:plan" });
        return await McpTestClient.ConnectAsync(new Uri($"{BaseUrl}/mcp"), token);
    }

    // Switches SHIP the way an agent does, by preview then apply, unless it already estimates in that unit.
    private static async Task UseUnitAsync(McpClient mcp, string unit)
    {
        if (await UnitAsync(mcp) == unit)
        {
            return;
        }

        var arguments = new Dictionary<string, object?> { ["project"] = Project, ["sprints"] = new { estimate_unit = unit } };
        arguments["plan"] = (await CallAsync(mcp, "update_project_settings", arguments)).GetProperty("plan").GetString();
        await CallAsync(mcp, "update_project_settings", arguments);
        (await UnitAsync(mcp)).ShouldBe(unit);
    }

    private static async Task<string?> UnitAsync(McpClient mcp)
    {
        var settings = await CallAsync(mcp, "project_settings", new() { ["project"] = Project, ["section"] = "sprints" });
        return settings.GetProperty("sprints").GetProperty("estimate_unit").GetString();
    }

    private static Dictionary<string, object?> Plan(string feature, params object[] stories) => new()
    {
        ["project"] = Project,
        ["feature"] = new
        {
            title = feature,
            goal = "Plans are sized by what agents really use.",
            measure = new { what = "Tasks that fit their size", today = "6 of 10", target = "9 of 10", by = "30 Nov 2026", source = "plan_status" },
        },
        ["shared_branch"] = "feat/token-journey",
        ["common_brief"] = "Common.",
        ["stories"] = stories,
    };

    private static object Story(string title, string wave, params Dictionary<string, object?>[] tasks) => new { title, wave, tasks };

    private static Dictionary<string, object?> Sized(string title, int contextK) => new()
    {
        ["title"] = title,
        ["brief"] = "Do it.",
        ["model"] = "mid",
        ["context_k"] = contextK,
    };

    // Applies a previewed plan; the task keys come back in the order they were sent.
    private static async Task<(string Feature, List<string> Tasks)> ApplyAsync(McpClient mcp, Dictionary<string, object?> arguments, JsonElement preview)
    {
        var apply = new Dictionary<string, object?>(arguments) { ["plan"] = preview.GetProperty("plan").GetString() };
        var applied = await CallAsync(mcp, "capture_plan", apply);
        applied.GetProperty("applied").GetBoolean().ShouldBeTrue();
        var tasks = applied.GetProperty("stories").EnumerateArray()
            .SelectMany(story => story.GetProperty("tasks").EnumerateArray())
            .Select(task => task.GetProperty("key").GetString()!)
            .ToList();
        return (applied.GetProperty("feature").GetString()!, tasks);
    }

    private static async Task WorkAsync(McpClient mcp, string task, int usedK, int startK, int compactions)
    {
        await CallAsync(mcp, "pick_up", new() { ["item"] = task });
        await CallAsync(mcp, "report_task", new()
        {
            ["item"] = task,
            ["status"] = "done",
            ["tests_run"] = new[] { "JourneyTests — 1 passed — 1 s" },
            ["context_used_k"] = usedK,
            ["context_start_k"] = startK,
            ["context_measured"] = true,
            ["compactions"] = compactions,
        });
    }

    private static List<string?> Warnings(JsonElement preview) =>
        [.. preview.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("message").GetString())];

    private static List<string> Tags(JsonElement item) =>
        [.. item.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!)];

    private static List<JsonElement> StatusTasks(JsonElement status) =>
    [
        .. status.GetProperty("waves").EnumerateArray()
            .SelectMany(wave => wave.GetProperty("stories").EnumerateArray())
            .SelectMany(story => story.GetProperty("tasks").EnumerateArray()),
    ];

    // Null in a points project; a client may also leave the property out.
    private static void NoEstimate(JsonElement item) =>
        (item.TryGetProperty("estimate", out var estimate) && estimate.ValueKind != JsonValueKind.Null).ShouldBeFalse(item.GetRawText());

    private static async Task<JsonElement> CallAsync(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        result.StructuredContent.ShouldNotBeNull($"{tool}: {string.Join(' ', result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text))}");
        result.IsError.ShouldNotBe(true, result.StructuredContent.Value.ToString());
        return result.StructuredContent.Value;
    }
}
