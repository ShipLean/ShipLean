using System.Net;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// A person talks to a running Cursor agent and then stops it: the comment becomes a follow-up on the live run, Stop cancels that run, the session ends
// canceled, and the agent is archived without a second cancel (Cursor reports the run cancelled by then).
[TestFixture]
internal class CommentAndStopJourney : CursorJourneyFixture
{
    private const string Running = """{"status":"RUNNING"}""";
    private const string Cancelled = """{"status":"CANCELLED"}""";

    [Test]
    public async Task CommentAndStop_WhenAPersonCommentsThenStops_ShouldSteerTheRunThenCancelAndArchiveIt()
    {
        var (_, itemId) = await ArrangeAsync();
        var sessionId = await StartAgentAsync(itemId);
        var agentId = CursorWire.AgentId;
        Cursor.Answer(CursorWire.GetRun, 200, Running);
        Cursor.Answer(CursorWire.StreamRun, 200, StillRunning, CursorWire.SseType);
        await DeliverAsync(sessionId);
        var beforeComment = Cursor.Received.Count(r => r.Route == CursorWire.CreateRun);

        using var commented = await Api.PostJsonAsync($"api/work-items/{itemId}/comments", new { body = "Please also cover empty input." });
        commented.StatusCode.ShouldBe(HttpStatusCode.OK);
        await DeliverAsync(sessionId);

        var steer = RequestsFor(CursorWire.CreateRun, agentId).ShouldHaveSingleItem();
        steer.Body.ShouldContain("Please also cover empty input.");
        Cursor.Received.Count(r => r.Route == CursorWire.CreateRun).ShouldBe(beforeComment + 1);
        (await StateAsync(sessionId)).ShouldNotBe("canceled");

        // The fake is told what Cursor reports once the cancel lands: the run is CANCELLED, so the end hook sees a terminal run and sends no second cancel.
        Cursor.Answer(CursorWire.GetRun, 200, Cancelled);
        using var stopped = await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session/stop");
        stopped.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DeliverAsync(sessionId);
        await UntilAsync(async () => await StateAsync(sessionId) == "canceled");
        await UntilAsync(() => Task.FromResult(RequestsFor(CursorWire.Archive, agentId).Any()));

        RequestsFor(CursorWire.CancelRun, agentId).Count.ShouldBe(1);
        RequestsFor(CursorWire.Archive, agentId).Count.ShouldBe(1);
        (await SessionReadAsync(itemId, sessionId))["endReason"]!.GetValue<string>().ShouldBe("canceled");
    }
}
