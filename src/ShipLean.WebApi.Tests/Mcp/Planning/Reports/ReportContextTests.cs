using System.Collections.Concurrent;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Reports;

// What report_task stores about the context a task really used (SHIP-177 contract C9). A class of its own, since each test
// that writes takes a task of the seeded plan.
[TestFixture]
public class ReportContextTests : ReportTestBase
{
    [OneTimeSetUp]
    public Task Seed() => SeedPlanAsync();

    // Partial on a task already started moves no state, so this also covers the report without a state move.
    [TestCase("done")]
    [TestCase("partial")]
    [TestCase("blocked")]
    public async Task Report_WhenContextMeasured_ShouldStoreAndReadBack(string status)
    {
        var task = NextTask();
        await PickUpAsync(task);

        var reply = await ReportAsync($$"""
            {"item":"{{task}}","status":"{{status}}",{{TestsRun}},"constraint_not_met":"No time.",
             "context_used_k":140,"context_start_k":43,"context_measured":true,"compactions":1}
            """);

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        (await ContextRowsOfAsync(task)).ShouldBe([new ContextRow(140, 43, true, 1)]);
        (await CommentsOfAsync(task)).Single().Body.ShouldContain("## Context used\n140k tokens, measured. 43k at the start. Compacted once.");
    }

    [TestCase("", null, null, "about 75k tokens, a guess.")]
    [TestCase(""","context_measured":false,"compactions":0""", null, 0, "about 75k tokens, a guess. Not compacted.")]
    [TestCase(""","context_start_k":75,"compactions":2""", 75, 2, "about 75k tokens, a guess. 75k at the start. Compacted twice.")]
    [TestCase(""","compactions":3""", null, 3, "about 75k tokens, a guess. Compacted 3 times.")]
    public async Task Report_WhenNotMeasured_ShouldSayItIsAGuess(string more, int? start, int? compactions, string line)
    {
        var task = NextTask();
        await PickUpAsync(task);

        var reply = await ReportAsync($$"""{"item":"{{task}}","status":"partial","context_used_k":75{{more}}}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        (await ContextRowsOfAsync(task)).ShouldBe([new ContextRow(75, start, false, compactions)]);
        (await CommentsOfAsync(task)).Single().Body.ShouldEndWith("## Context used\n" + line);
    }

    [Test]
    public async Task Report_WhenPartialMovesNoState_ShouldPublishCommentsChangedOnce()
    {
        var task = NextTask();
        await PickUpAsync(task);
        var seen = new ConcurrentQueue<CommentsChanged>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(SeedIds.Projects.Ship, e =>
        {
            if (e is CommentsChanged changed)
            {
                seen.Enqueue(changed);
            }
            return Task.CompletedTask;
        });

        var reply = await ReportAsync($$"""{"item":"{{task}}","status":"partial"}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        await using var connection = await OpenDatabaseAsync();
        var id = await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @task", new { task });
        seen.ShouldBe([new CommentsChanged(SeedIds.Projects.Ship, id)]);
    }

    [TestCase("\"context_measured\":true", "context_measured")]
    [TestCase("\"context_used_k\":-1", "context_used_k")]
    [TestCase("\"context_used_k\":10001", "context_used_k")]
    [TestCase("\"context_used_k\":50,\"context_start_k\":-1", "context_start_k")]
    [TestCase("\"context_used_k\":10000,\"context_start_k\":10001", "context_start_k")]
    [TestCase("\"context_used_k\":50,\"context_start_k\":51", "context_start_k")]
    [TestCase("\"context_start_k\":40", "context_start_k")]
    [TestCase("\"context_used_k\":50,\"compactions\":-1", "compactions")]
    [TestCase("\"context_used_k\":50,\"compactions\":10001", "compactions")]
    [TestCase("\"compactions\":0", "compactions")]
    public async Task Report_WhenRefused_ShouldStoreNoContext(string arguments, string field)
    {
        var reply = await ReportAsync($$"""{"item":"{{RefusedTask}}","status":"partial",{{arguments}}}""");

        ErrorOf(reply).ShouldBe((ApiErrorCodes.Validation, field));
        reply.ResultText().ShouldContain(field);
        (await ContextRowsOfAsync(RefusedTask)).ShouldBeEmpty();
        (await CommentsOfAsync(RefusedTask)).ShouldBeEmpty();
    }

    [TestCase("context_used_k", "\"context_used_k\":140000")]
    [TestCase("context_start_k", "\"context_used_k\":140,\"context_start_k\":43000")]
    public async Task Report_WhenSentInTokens_ShouldSayTheUnit(string field, string arguments)
    {
        var reply = await ReportAsync($$"""{"item":"{{RefusedTask}}","status":"partial",{{arguments}}}""");

        ErrorOf(reply).ShouldBe((ApiErrorCodes.Validation, field));
        reply.ResultText().ShouldContain($"{field} is in thousands of tokens (so 140000 tokens is 140), from 0 to 10000");
    }

    [Test]
    public async Task Report_WhenRefused_ShouldStoreNoContextForAnotherReason()
    {
        var reply = await ReportAsync($$"""{"item":"{{RefusedTask}}","status":"done","context_used_k":50,"context_measured":true}""");

        ErrorOf(reply).ShouldBe((ApiErrorCodes.Validation, "tests_run"));
        (await ContextRowsOfAsync(RefusedTask)).ShouldBeEmpty();
    }

    private static (string? Code, string? Field) ErrorOf(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue();
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString(), error.GetProperty("field").GetString());
    }
}
