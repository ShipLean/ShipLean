using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;

namespace ShipLean.WebApi.Tests.AgentDispatch.RitualSessions;

// A ritual's session goes quiet like any other: 30 minutes of silence make a working one stale, a waiting one never, and new activity brings it back
// unless another run of the ritual is live.
[TestFixture]
public class RitualSessionStaleTests : RitualSessionFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private AgentStaleSweeper Sweeper(FakeTimeProvider clock)
        => new(Host.Services.GetRequiredService<NpgsqlDataSource>(), Host.Services.GetRequiredService<AgentSessionNotifier>(), clock);

    [Test]
    public async Task Sweep_WhenAWorkingRitualSessionWasQuietFor30Minutes_ShouldMakeItStale()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, at: Start);
        var clock = new FakeTimeProvider(Start.AddMinutes(29));

        await Sweeper(clock).SweepAsync(CancellationToken.None);
        (await StateAsync(database, run.SessionId)).ShouldBe("working");

        clock.Advance(TimeSpan.FromMinutes(2));
        await Sweeper(clock).SweepAsync(CancellationToken.None);

        (await StateAsync(database, run.SessionId)).ShouldBe("stale");
        (await database.QuerySingleAsync<string>("SELECT end_reason FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldBe(AgentEndReasons.Stale);
    }

    [Test]
    public async Task Sweep_WhenARitualSessionWaitsForAnAnswer_ShouldNeverMakeItStale()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "inputRequired", Start);

        await Sweeper(new FakeTimeProvider(Start.AddDays(3))).SweepAsync(CancellationToken.None);

        (await StateAsync(database, run.SessionId)).ShouldBe("inputRequired");
    }

    [Test]
    public async Task Activity_OnAStaleRitualSession_ShouldReviveIt()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "stale");

        await ReportAsync(run, "thought", "Back again.");

        (await StateAsync(database, run.SessionId)).ShouldBe("working");
    }

    [Test]
    public async Task Activity_WhenAnotherRunOfTheRitualIsLive_ShouldKeepAStaleRitualSessionStale()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "stale");
        var other = await AddRunAsync(database, run, "working");

        await ReportAsync(run, "thought", "Back again.");

        (await StateAsync(database, run.SessionId)).ShouldBe("stale");
        (await StateAsync(database, other)).ShouldBe("working");
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_activity WHERE session_id = @id", new { id = run.SessionId })).ShouldBe(1);
    }
}
