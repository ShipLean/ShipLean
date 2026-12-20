using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorLeaderHandoverTests : CursorWatchFixture
{
    [Test]
    public async Task Pass_WhenTheLeaderStops_ShouldLetAnotherInstanceLeadAndReadTheSessions()
    {
        await UntilAsync(() => Task.FromResult(Watcher.IsLeader));
        using var second = ActivatorUtilities.CreateInstance<CursorRunWatcher>(Host.Services);
        await second.StartAsync(CancellationToken.None);
        second.IsLeader.ShouldBeFalse();
        await Watcher.StopAsync(CancellationToken.None);

        await UntilAsync(() =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return Task.FromResult(second.IsLeader);
        });
        var arranged = await ArrangeAsync(agentId: "bc-handover");
        Doubles.Api.ScriptStream([new("thought", "Read by the new leader", null), Status("FINISHED")]);
        await UntilAsync(async () =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return (await SessionAsync(arranged)).State == "completed";
        });

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-handover").ShouldHaveSingleItem();
        await second.StopAsync(CancellationToken.None);
    }
}
