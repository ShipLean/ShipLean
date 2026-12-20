using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// Start agent on a Cursor connection to the end of a run: the agent is created on Cursor as the person who started it, the run watcher reads the run
// to its end, the session completes, and the end hook archives the agent once.
[TestFixture]
internal class StartRunsAndArchivesJourney : CursorJourneyFixture
{
    [Test]
    public async Task StartRunsAndArchives_WhenARunFinishes_ShouldCreateTheAgentCompleteTheSessionAndArchiveItOnce()
    {
        var (_, itemId) = await ArrangeAsync();

        var sessionId = await StartAgentAsync(itemId);
        var agentId = CursorWire.AgentId;
        (await StateAsync(sessionId)).ShouldBe("submitted");
        await DeliverAsync(sessionId);

        var created = CreateOf(sessionId);
        created.Bearer.ShouldBe(CursorWire.SubToken);
        var working = await SessionReadAsync(itemId, sessionId);
        working["urls"]!.AsArray().Select(u => u!["url"]!.GetValue<string>()).ShouldContain(CursorWire.AgentUrl);

        Clock.Advance(TimeSpan.FromSeconds(30));
        await UntilAsync(async () => await StateAsync(sessionId) == "completed");

        var done = await SessionReadAsync(itemId, sessionId);
        done["state"]!.GetValue<string>().ShouldBe("completed");
        done["live"]!.GetValue<bool>().ShouldBeFalse();
        await UntilAsync(() => Task.FromResult(RequestsFor(CursorWire.Archive, agentId).Any()));
        RequestsFor(CursorWire.Archive, agentId).Count.ShouldBe(1);
        RequestsFor(CursorWire.CancelRun, agentId).ShouldBeEmpty();
    }
}
