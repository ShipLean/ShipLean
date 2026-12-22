using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorCancelledRunTests : CursorWatchFixture
{
    [Test]
    public async Task ReadAsync_WhenTheRunWasCancelledInsideCursor_ShouldEndTheSessionCanceledWithOneFinish()
    {
        var arranged = await ArrangeAsync(agentId: "bc-cancelled");
        Doubles.Api.ScriptStream([new("thought", "Starting", null), Status("CANCELLED")]);
        var before = Finishes();

        await ReadAsync(arranged);

        (await SessionAsync(arranged)).ShouldBe(("canceled", AgentEndReasons.Canceled, "Cursor cancelled the run."));
        Finishes().ShouldBe(before + 1);
        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-cancelled").ShouldHaveSingleItem();
    }

    [Test]
    public async Task ReadAsync_WhenStopEndedTheSessionBeforeTheCancelledStatusWasRead_ShouldKeepStopsStateAndTrackNoFinish()
    {
        var arranged = await ArrangeAsync(agentId: "bc-cancelled-stop");
        Doubles.Api.ScriptStream([new("thought", "Starting", null), Status("CANCELLED")]);
        var before = Finishes();

        // The usage is written before the cancel, so this trigger ends the session first; reordering those two fails the finish count here.
        // Storing the usage is the moment Stop ends the session: the write that stores it ends it too.
        await WithTriggerAsync(
            """
            CREATE FUNCTION watch_test_fn() RETURNS trigger AS $$ BEGIN
                NEW.state = 'canceled'; NEW.ended_at = now(); NEW.end_reason = 'canceled'; NEW.end_detail = 'by Stop';
                RETURN NEW; END $$ LANGUAGE plpgsql
            """,
            "CREATE TRIGGER watch_test BEFORE UPDATE OF usage ON agent_session FOR EACH ROW EXECUTE FUNCTION watch_test_fn()",
            () => ReadAsync(arranged));

        (await SessionAsync(arranged)).ShouldBe(("canceled", AgentEndReasons.Canceled, "by Stop"));
        Finishes().ShouldBe(before);
    }
}
