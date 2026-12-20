using ShipLean.Application.Features.AgentDispatch;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorKeepAliveTests : CursorWatchFixture
{
    [Test]
    public async Task ReadAsync_WhenARunningRunHoldsAnOpenSilentStreamPastTheStaleWindow_ShouldKeepTheSessionLive()
    {
        var arranged = await ArrangeAsync(agentId: "bc-keep-alive");
        Doubles.Api.ScriptStream([new("thought", "Started", null), Status("RUNNING")], thenStayOpen: true);
        using var stop = new CancellationTokenSource(Wait);
        var reading = Watcher.ReadAsync(arranged.SessionId, stop.Token);
        await using var database = await OpenDatabaseAsync();
        // The thought is written before the RUNNING status is read, and the status is the next event: the run is known to be running once the stream is open and the thought is in.
        await UntilAsync(async () => (await ActivitiesAsync(arranged)).Count == 1);

        // Seven times five minutes of silence: well past the 30 minute window, with no event at all.
        for (var step = 0; step < 7; step++)
        {
            Doubles.Clock.Advance(TimeSpan.FromMinutes(5));
            await UntilAsync(async () => await LastActivityAsync(database, arranged) == Doubles.Clock.GetUtcNow());
        }

        (await Host.Services.GetRequiredService<AgentStaleSweeper>().SweepAsync(CancellationToken.None)).ShouldBe(0);
        (await SessionAsync(arranged)).State.ShouldBe("working");
        await stop.CancelAsync();
        await reading;
    }

    [Test]
    public async Task SweepAsync_WhenNothingReadsTheRun_ShouldMakeTheSilentSessionStale()
    {
        var arranged = await ArrangeAsync(agentId: "bc-keep-alive-control", runId: null);
        Doubles.Clock.Advance(TimeSpan.FromMinutes(35));

        await Host.Services.GetRequiredService<AgentStaleSweeper>().SweepAsync(CancellationToken.None);

        (await SessionAsync(arranged)).State.ShouldBe("stale");
    }
}
