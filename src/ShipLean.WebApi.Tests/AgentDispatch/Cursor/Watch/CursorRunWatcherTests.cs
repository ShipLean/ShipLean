using Dapper;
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

        // The watcher asks once, and the end hook asks once more before it archives the agent (D28).
        CallsFor(nameof(ICursorAgentsApi.GetRunAsync), "bc-watch-drop-done").Count.ShouldBe(2);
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
    public async Task ReadAsync_WhenThisInstanceAlreadyReadsTheSession_ShouldReadNothingAndPostNothing()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-one-reader");
        Doubles.Api.ScriptStream([new("thought", "From the first reader", null), Status("RUNNING")], thenStayOpen: true);
        using var stop = new CancellationTokenSource(Wait);
        var first = Watcher.ReadAsync(arranged.SessionId, stop.Token);
        await UntilAsync(async () => (await ActivitiesAsync(arranged)).Count == 1);

        await Watcher.ReadAsync(arranged.SessionId, stop.Token);

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-one-reader").ShouldHaveSingleItem();
        (await ActivitiesAsync(arranged)).ShouldBe([("thought", "From the first reader", null)]);
        await stop.CancelAsync();
        await first;
    }

    [Test]
    public async Task ReadAsync_WhenTwoThoughtsHaveTheSameTextAndDifferentEventIds_ShouldWriteTwoActivities()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-ids");
        Doubles.Api.ScriptStream([new("action", "Run tests", null, "1"), new("action", "Run tests", null, "2"), new("action", "Run tests", null, "2")], thenFail: Dropped());
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));

        await ReadAsync(arranged);

        (await ActivitiesAsync(arranged)).Count.ShouldBe(2);
    }

    [Test]
    public async Task ReadAsync_WhenTheRunWasStartedAgainAfterItsResponse_ShouldNotLetTheOldResponseEndTheSession()
    {
        var arranged = await ArrangeAsync(agentId: "bc-watch-new-run");
        Doubles.Api.ScriptStream([new("thought", "Working", null), new("response", "Done with run one", null), Status("FINISHED")]);
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("FINISHED", null));

        // Writing the thought is the moment a follow-up starts run-2 on the session.
        await WithTriggerAsync(
            """
            CREATE FUNCTION watch_test_fn() RETURNS trigger AS $$ BEGIN UPDATE agent_session SET external_run_id = 'run-2' WHERE id = NEW.session_id; RETURN NEW; END $$ LANGUAGE plpgsql
            """,
            "CREATE TRIGGER watch_test AFTER INSERT ON agent_activity FOR EACH ROW EXECUTE FUNCTION watch_test_fn()",
            () => ReadAsync(arranged));

        (await SessionAsync(arranged)).State.ShouldBe("working");
        (await ActivitiesAsync(arranged)).ShouldBe([("thought", "Working", null)]);
    }

    [Test]
    public async Task ReadAsync_WhenTheSessionHasNoRunId_ShouldNotOpenAStream()
    {
        var arranged = await ArrangeAsync(runId: null, agentId: "bc-watch-no-run");

        await ReadAsync(arranged);

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-no-run").ShouldBeEmpty();
    }

    [Test]
    public async Task ReadAsync_WhenTheFirstEndWriteFails_ShouldEndTheSessionOnALaterPass()
    {
        await UntilAsync(LeaderHeldAsync);
        var arranged = await ArrangeAsync(agentId: "bc-watch-end-retry");
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE agent_session SET end_detail = 'armed' WHERE id = @id", new { id = arranged.SessionId });
        }

        Doubles.Api.ScriptStream([new("response", "Done after a blip", null), Status("FINISHED")]);

        // Storing the usage is the first end write: it fails while the session is armed. The run is read again by a later pass, which only happens if it was not marked ended.
        await WithTriggerAsync(
            """
            CREATE FUNCTION watch_test_fn() RETURNS trigger AS $$ BEGIN
                IF OLD.end_detail = 'armed' THEN RAISE EXCEPTION 'the end write failed'; END IF;
                RETURN NEW; END $$ LANGUAGE plpgsql
            """,
            "CREATE TRIGGER watch_test BEFORE UPDATE OF usage ON agent_session FOR EACH ROW EXECUTE FUNCTION watch_test_fn()",
            () => UntilAsync(() =>
            {
                Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
                return Task.FromResult(CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-watch-end-retry").Count >= 2);
            }));
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE agent_session SET end_detail = NULL WHERE id = @id", new { id = arranged.SessionId });
        }

        await UntilAsync(async () =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return (await SessionAsync(arranged)).State == "completed";
        });

        (await ActivitiesAsync(arranged)).ShouldContain(a => a.Type == "response" && a.Body == "Done after a blip");
    }
}
