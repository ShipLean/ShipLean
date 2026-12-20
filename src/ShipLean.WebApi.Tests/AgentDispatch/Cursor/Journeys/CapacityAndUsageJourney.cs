using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// A full Cursor pool and the way out of it: a refused create ends the session failed with the capacity reason (twice, when Retry meets the same full pool and
// nothing is retried by itself), and once Cursor has room the new session runs to its end with the run's usage on the session read (D9).
[TestFixture]
internal class CapacityAndUsageJourney : CursorJourneyFixture
{
    private const string Full = """{"error":{"message":"All workers are busy: no capacity right now."}}""";

    [Test]
    public async Task CapacityAndUsage_WhenThePoolIsFullThenFrees_ShouldEndWithTheReasonAndThenCarryTheRunsUsage()
    {
        var (_, itemId) = await ArrangeAsync();
        Cursor.Answer(CursorWire.CreateAgent, 429, Full);

        var first = await StartAgentAsync(itemId);
        await DeliverAsync(first);

        await UntilAsync(async () => await StateAsync(first) == "failed");
        var refused = await SessionReadAsync(itemId, first);
        refused["endReason"]!.GetValue<string>().ShouldBe("capacity");
        refused["endText"]!.GetValue<string>().ShouldContain("All workers are busy");
        refused["usage"].ShouldBeNull();
        var creates = Cursor.Received.Count(r => r.Route == CursorWire.CreateAgent);
        creates.ShouldBe(1);

        var retried = await StartAgentAsync(itemId);
        await DeliverAsync(retried);
        await UntilAsync(async () => await StateAsync(retried) == "failed");

        retried.ShouldNotBe(first);
        (await SessionReadAsync(itemId, retried))["endReason"]!.GetValue<string>().ShouldBe("capacity");
        Cursor.Received.Count(r => r.Route == CursorWire.CreateAgent).ShouldBe(creates + 1);

        Cursor.Answer(CursorWire.CreateAgent, 201, CursorWire.AgentCreatedBody);
        var running = await StartAgentAsync(itemId);
        await DeliverAsync(running);
        Clock.Advance(TimeSpan.FromSeconds(30));
        await UntilAsync(async () => await StateAsync(running) == "completed");

        await UntilAsync(async () => (await SessionReadAsync(itemId, running))["usage"] is not null);
        var finished = await SessionReadAsync(itemId, running);
        finished["usage"]!["inputTokens"]!.GetValue<long>().ShouldBe(1200);
        finished["usage"]!["outputTokens"]!.GetValue<long>().ShouldBe(340);
        finished["usage"]!["costUsd"]!.GetValue<decimal>().ShouldBe(0.42m);
    }
}
