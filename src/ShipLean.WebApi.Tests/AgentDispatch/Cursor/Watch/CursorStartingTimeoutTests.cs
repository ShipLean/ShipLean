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
        // The end hook asks again after the watcher's cancel and Cursor then reports the run cancelled (D28), so nothing is cancelled twice.
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("CREATING", null), new CursorRun("CANCELLED", null));
        Doubles.Api.ScriptStream([], thenStayOpen: true);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-late").ShouldHaveSingleItem();
        (await SessionAsync(arranged)).ShouldBe(("failed", AgentEndReasons.AgentError, CursorRunMap.StartedTooLate));
    }

    [Test]
    public async Task ReadAsync_WhenTheRunIsStillStartingBeforeFifteenMinutes_ShouldNotCancelIt()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-early", startedAgo: TimeSpan.FromMinutes(14));
        // The run finishes, so the end hook finds it terminal and cancels nothing (D28).
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("CREATING", null), new CursorRun("FINISHED", null));
        Doubles.Api.ScriptStream([Status("FINISHED")]);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-early").ShouldBeEmpty();
        (await SessionAsync(arranged)).State.ShouldBe("completed");
    }

    [Test]
    public async Task ReadAsync_WhenTheRunIsRunningAfterFifteenMinutes_ShouldLetItRun()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-running", startedAgo: TimeSpan.FromMinutes(16));
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null), new CursorRun("FINISHED", null));
        Doubles.Api.ScriptStream([Status("FINISHED")]);

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-running").ShouldBeEmpty();
        (await SessionAsync(arranged)).ShouldBe(("completed", AgentEndReasons.Completed, null));
    }

    [Test]
    public async Task ReadAsync_WhenTheStreamIsOpenAndTheRunStaysStartingPastFifteenMinutes_ShouldCancelItFromTheTimer()
    {
        var arranged = await ArrangeAsync(agentId: "bc-start-timer", startedAgo: TimeSpan.FromMinutes(1));
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("CREATING", null), new CursorRun("CANCELLED", null));
        Doubles.Api.ScriptStream([], thenStayOpen: true);
        using var stop = new CancellationTokenSource(Wait);
        var reading = Watcher.ReadAsync(arranged.SessionId, stop.Token);
        await UntilAsync(() => Task.FromResult(CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-start-timer").Count == 1));

        await UntilAsync(async () =>
        {
            Doubles.Clock.Advance(TimeSpan.FromMinutes(1));
            return (await SessionAsync(arranged)).State == "failed";
        });

        await reading;
        CallsFor(nameof(ICursorAgentsApi.CancelRunAsync), "bc-start-timer").ShouldHaveSingleItem();
        (await SessionAsync(arranged)).ShouldBe(("failed", AgentEndReasons.AgentError, CursorRunMap.StartedTooLate));
    }
}
