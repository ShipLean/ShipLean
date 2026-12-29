using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Logging;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

// The host's own watcher is the leader here; a second instance on the same database is not.
[TestFixture]
internal class CursorLeaderTests : CursorWatchFixture
{
    private readonly RecordedLogs _logs = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        Doubles.Services(services);
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(_logs));
    };

    [Test]
    public async Task Pass_WhenAnotherInstanceIsTheLeader_ShouldLeaveTheReadingToTheLeader()
    {
        await UntilAsync(() => LeaderHeldAsync());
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
        await second.StopAsync(CancellationToken.None);
    }

    [Test]
    public async Task Pass_WhenARunWasSeenEndedAndItsSessionIsStillLiveOnIt_ShouldNotReadItAgain()
    {
        await UntilAsync(() => LeaderHeldAsync());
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

    [Test]
    public async Task Pass_WhenTheCandidatesQueryFailsOnce_ShouldKeepTheOpenReaders()
    {
        await UntilAsync(LeaderHeldAsync);
        var open = await ArrangeAsync(agentId: "bc-leader-blip-open");
        Doubles.Api.ScriptStream([new("thought", "Working", null)], thenStayOpen: true);
        await UntilAsync(() =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return Task.FromResult(CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-leader-blip-open").Count == 1);
        });
        await using var database = await OpenDatabaseAsync();

        // A pass while the query cannot run: its failure is logged and nothing is dropped.
        var before = FailedPasses();
        await Dapper.SqlMapper.ExecuteAsync(database, "ALTER TABLE agent_connection RENAME COLUMN type TO type_blip");
        try
        {
            await UntilAsync(() =>
            {
                Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
                return Task.FromResult(FailedPasses() > before);
            });
        }
        finally
        {
            await Dapper.SqlMapper.ExecuteAsync(database, "ALTER TABLE agent_connection RENAME COLUMN type_blip TO type");
        }

        // The next pass reads the second session; the first one's reader was not cancelled, so it is not opened again.
        var next = await ArrangeAsync(agentId: "bc-leader-blip-next");
        await UntilAsync(() =>
        {
            Doubles.Clock.Advance(CursorRunWatcher.PassEvery);
            return Task.FromResult(CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-leader-blip-next").Count > 0);
        });
        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-leader-blip-open").ShouldHaveSingleItem();
        (await SessionAsync(open)).State.ShouldBe("working");
        (await SessionAsync(next)).State.ShouldBe("working");
    }

    private int FailedPasses() => _logs.Events.Count(e => e.Contains("The Cursor run watcher pass failed", StringComparison.Ordinal));
}
