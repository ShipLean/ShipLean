using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

// The host's own watcher is the leader here; a second instance on the same database is not.
[TestFixture]
internal class CursorLeaderTests : CursorWatchFixture
{
    [Test]
    public async Task Pass_WhenAnotherInstanceIsTheLeader_ShouldLeaveTheReadingToTheLeader()
    {
        await UntilAsync(() => Task.FromResult(Watcher.IsLeader));
        var arranged = await ArrangeAsync(agentId: "bc-leader-one");
        using var second = ActivatorUtilities.CreateInstance<CursorRunWatcher>(Host.Services);
        await second.StartAsync(CancellationToken.None);
        Doubles.Api.ScriptStream([new("thought", "Read once", null), Status("FINISHED")]);

        await UntilAsync(async () =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return (await SessionAsync(arranged)).State == "completed";
        });

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-leader-one").ShouldHaveSingleItem();
        second.IsLeader.ShouldBeFalse();
        await second.StopAsync(CancellationToken.None);
    }

    [Test]
    public async Task Pass_WhenARunWasSeenEndedAndItsSessionIsStillLiveOnIt_ShouldNotReadItAgain()
    {
        await UntilAsync(() => Task.FromResult(Watcher.IsLeader));
        var ended = await ArrangeAsync(agentId: "bc-leader-ended");
        var other = await ArrangeAsync(agentId: "bc-leader-other");
        Doubles.Api.ScriptStream([Status("FINISHED")]);
        await ReadAsync(ended);
        await using (var database = await OpenDatabaseAsync())
        {
            await Dapper.SqlMapper.ExecuteAsync(database, "UPDATE agent_session SET state = 'working', ended_at = NULL, end_reason = NULL WHERE id = @id", new { id = ended.SessionId });
        }

        // The pass reads the other session; the ended run's session is live again but its run was seen ended.
        await UntilAsync(async () =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return (await SessionAsync(other)).State == "completed";
        });

        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-leader-ended").ShouldHaveSingleItem();
    }
}
