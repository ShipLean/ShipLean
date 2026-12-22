using ShipLean.Application.Features.AgentDispatch;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// A Cursor agent that never calls ShipLean (D18): 25 minutes after its run was created the session fails as an agent error, and because Cursor still
// reports the run live, the end hook cancels it before archiving the agent (D28), once each.
[TestFixture]
internal class UnreachableAgentJourney : CursorJourneyFixture
{
    [Test]
    public async Task Unreachable_WhenTheAgentNeverContactsShipLean_ShouldFailTheSessionCancelTheRunAndArchiveTheAgentOnce()
    {
        var (_, itemId) = await ArrangeAsync();
        Cursor.Answer(CursorWire.GetRun, 200, """{"status":"RUNNING"}""");
        Cursor.Answer(CursorWire.StreamRun, 200, StillRunning, CursorWire.SseType);
        var sessionId = await StartAgentAsync(itemId);
        var agentId = CursorWire.AgentId;
        await DeliverAsync(sessionId);
        RequestsFor(CursorWire.CancelRun, agentId).ShouldBeEmpty();

        Clock.Advance(TimeSpan.FromMinutes(26));
        await UntilAsync(async () => await StateAsync(sessionId) == "failed");
        await UntilAsync(() => Task.FromResult(RequestsFor(CursorWire.Archive, agentId).Any()));

        var ended = await SessionReadAsync(itemId, sessionId);
        ended["endReason"]!.GetValue<string>().ShouldBe("agentError");
        // The panel prefixes the stored detail with "The agent reported an error: ".
        ended["endText"]!.GetValue<string>().ShouldEndWith(AgentUnreachableSweeper.Detail);
        var cancel = RequestsFor(CursorWire.CancelRun, agentId).ShouldHaveSingleItem();
        cancel.Path.ShouldEndWith("/runs/run-1/cancel");
        RequestsFor(CursorWire.Archive, agentId).Count.ShouldBe(1);
        Cursor.Received.Select(r => r.Route).Where(route => route is CursorWire.CancelRun or CursorWire.Archive).ToList()
            .ShouldBe([CursorWire.CancelRun, CursorWire.Archive]);
    }
}
