using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorStartingTimeoutTests : CursorWatchFixture
{
    [Test]
    public async Task ReadAsync_WhenTheRunIsStillStartingAfterFifteenMinutes_ShouldCancelItAndFailTheSessionWithAPlainReason()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-late", startedAgo: TimeSpan.FromMinutes(16));
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("CREATING", null));
        Doubles.Api.ScriptStream([], thenStayOpen: true);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-late").ShouldHaveSingleItem();
        (await SessionAsync(arranged)).ShouldBe(("failed", AgentEndReasons.AgentError, CursorRunMap.StartedTooLate));
    }

    [Test]
    public async Task ReadAsync_WhenTheRunIsStillStartingBeforeFifteenMinutes_ShouldNotCancelIt()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-early", startedAgo: TimeSpan.FromMinutes(14));
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("CREATING", null));
        Doubles.Api.ScriptStream([Status("FINISHED")]);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-early").ShouldBeEmpty();
        (await SessionAsync(arranged)).State.ShouldBe("completed");
    }

    [Test]
    public async Task ReadAsync_WhenTheRunIsRunningAfterFifteenMinutes_ShouldLetItRun()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-running", startedAgo: TimeSpan.FromMinutes(16));
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));
        Doubles.Api.ScriptStream([Status("FINISHED")]);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-running").ShouldBeEmpty();
        (await SessionAsync(arranged)).ShouldBe(("completed", AgentEndReasons.Completed, null));
    }
}
