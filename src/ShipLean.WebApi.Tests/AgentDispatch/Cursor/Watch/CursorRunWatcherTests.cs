using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using Microsoft.Extensions.DependencyInjection;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorRunWatcherTests : CursorWatchFixture
{
    private static CursorApiException Dropped() => new(null, string.Empty, CursorRefusalKind.Transient, "The Cursor stream kept closing before the run ended.");

    [Test]
    public async Task ReadAsync_WhenTheStreamDropsAndTheRunFinished_ShouldAskForTheRunAndCompleteTheSession()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-drop-done");
        Doubles.Api.ScriptStream([new("thought", "Almost there", null)], thenFail: Dropped());
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("FINISHED", "Opened the pull request."));

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.GetRunAsync), "bc-watch-drop-done").ShouldHaveSingleItem();
        (await ActivitiesAsync(arranged)).ShouldBe([("response", "Opened the pull request.", null), ("thought", "Almost there", null)], ignoreOrder: true);
        (await SessionAsync(arranged)).ShouldBe(("completed", AgentEndReasons.Completed, null));
    }

    [Test]
    public async Task ReadAsync_WhenTheStreamDropsAndTheRunIsStillRunning_ShouldLeaveTheSessionLiveToBeReadAgain()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-drop-running");
        Doubles.Api.ScriptStream([new("thought", "Still working", null)], thenFail: Dropped());
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));

        await ReadAsync(arranged);

        (await SessionAsync(arranged)).State.ShouldBe("working");
    }

    [Test]
    public async Task ReadAsync_WhenTheSameEventsAreReplayed_ShouldWriteEachActivityOnce()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-replay");
        Doubles.Api.ScriptStream([new("thought", "Once", null), new("action", "Run tests", null), new("thought", "Once", null), new("action", "Run tests", null)], thenFail: Dropped());
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));

        await ReadAsync(arranged);

        (await ActivitiesAsync(arranged)).ShouldBe([("action", null, "Run tests"), ("thought", "Once", null)], ignoreOrder: true);
    }

    [Test]
    public async Task ReadAsync_WhenAnotherInstanceIsReadingTheSession_ShouldReadNothingAndPostNothing()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-lease");
        Doubles.Api.ScriptStream([new("thought", "From the first reader", null), Status("RUNNING")], thenStayOpen: true);
        using var stop = new CancellationTokenSource(Wait);
        var first = Watcher.ReadAsync(arranged.SessionId, stop.Token);
        await UntilAsync(async () => (await ActivitiesAsync(arranged)).Count == 1);
        var second = ActivatorUtilities.CreateInstance<CursorRunWatcher>(Host.Services);

        await second.ReadAsync(arranged.SessionId, stop.Token);

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-lease").ShouldHaveSingleItem();
        (await ActivitiesAsync(arranged)).ShouldBe([("thought", "From the first reader", null)]);
        await stop.CancelAsync();
        await first;
    }

    [Test]
    public async Task ReadAsync_WhenTheFirstReaderIsDone_ShouldLetAnotherInstanceTakeTheSession()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-lease-free");
        Doubles.Api.ScriptStream([new("thought", "Read", null)], thenFail: Dropped());
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));
        await ReadAsync(arranged);
        var second = ActivatorUtilities.CreateInstance<CursorRunWatcher>(Host.Services);

        await second.ReadAsync(arranged.SessionId, CancellationToken.None);

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-lease-free").Count.ShouldBe(2);
    }

    [Test]
    public async Task ReadAsync_WhenTheSessionHasNoRunId_ShouldNotOpenAStream()
    {
        var arranged = await ArrangeAsync(runId: null, agentId: "bc-watch-no-run");

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-no-run").ShouldBeEmpty();
    }
}
