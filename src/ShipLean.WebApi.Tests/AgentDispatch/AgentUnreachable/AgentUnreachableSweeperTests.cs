using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch.Cursor;
using ShipLean.WebApi.Tests.AgentDispatch.Transports;

namespace ShipLean.WebApi.Tests.AgentDispatch.AgentUnreachable;

// A cursor-cloud session whose run is going but whose agent never called ShipLean fails 25 minutes after the Cursor run was created (15 minutes starting plus 10).
[TestFixture]
public class AgentUnreachableSweeperTests : ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly CursorDispatchArrange.Doubles _doubles = new(Start);

    private readonly RecordingEndHooks _hooks = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        _doubles.Services(services);
        services.AddSingleton<IAgentSessionEndHooks>(_hooks);
    };

    private AgentUnreachableSweeper Sweeper => Host.Services.GetRequiredService<AgentUnreachableSweeper>();

    private async Task<CursorDispatchArrange> ArrangeAsync(DateTimeOffset? runStartedAt = null, bool queueCreated = false)
    {
        await using var database = await OpenDatabaseAsync();
        return await CursorDispatchArrange.CreateAsync(
            database, Api, Host.Services, externalAgentId: "bc-1", externalRunId: "run-1", runStartedAt: runStartedAt ?? _doubles.Clock.GetUtcNow(), queueCreated: queueCreated);
    }

    private async Task<(string State, string? Reason, string? Detail)> SessionAsync(Guid sessionId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(string, string?, string?)>(
            "SELECT state, end_reason, end_detail FROM agent_session WHERE id = @sessionId", new { sessionId });
    }

    [Test]
    public async Task SweepAsync_WhenTheAgentNeverCalledShipLeanTwentyFiveMinutesAfterTheRunWasCreated_ShouldFailTheSessionWithTheReason()
    {
        var arranged = await ArrangeAsync();
        _doubles.Clock.Advance(TimeSpan.FromMinutes(25));

        await Sweeper.SweepAsync(CancellationToken.None);

        (await SessionAsync(arranged.SessionId)).ShouldBe(("failed", AgentEndReasons.AgentError, AgentUnreachableSweeper.Detail));
        AgentUnreachableSweeper.Detail.ShouldContain("couldn't reach ShipLean");
    }

    [Test]
    public async Task SweepAsync_WhenTheRunWasCreatedLessThanTwentyFiveMinutesAgo_ShouldLeaveTheSession()
    {
        var arranged = await ArrangeAsync();
        _doubles.Clock.Advance(TimeSpan.FromMinutes(24) + TimeSpan.FromSeconds(59));

        var failed = await Sweeper.SweepAsync(CancellationToken.None);

        failed.ShouldBe(0);
        (await SessionAsync(arranged.SessionId)).State.ShouldBe("working");
    }

    [Test]
    public async Task SweepAsync_WhenTheAgentHasCalledShipLean_ShouldLeaveTheSession()
    {
        var arranged = await ArrangeAsync();
        await Host.Services.GetRequiredService<IAgentSessionTokens>().MarkContactedAsync(arranged.SessionId);
        _doubles.Clock.Advance(TimeSpan.FromHours(2));

        var failed = await Sweeper.SweepAsync(CancellationToken.None);

        failed.ShouldBe(0);
        (await SessionAsync(arranged.SessionId)).State.ShouldBe("working");
    }

    [Test]
    public async Task SweepAsync_WhenNoRunWasCreatedYet_ShouldLeaveTheSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, externalAgentId: "bc-1", externalRunId: "run-1");
        _doubles.Clock.Advance(TimeSpan.FromHours(2));

        var failed = await Sweeper.SweepAsync(CancellationToken.None);

        failed.ShouldBe(0);
        (await SessionAsync(arranged.SessionId)).State.ShouldBe("working");
    }

    [Test]
    public async Task SweepAsync_WhenTheSessionIsOnALinearCompatibleConnection_ShouldLeaveTheSession()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE agent_connection SET type = 'linear-compatible' WHERE id = @id", new { id = arranged.ConnectionId });
        _doubles.Clock.Advance(TimeSpan.FromHours(2));

        var failed = await Sweeper.SweepAsync(CancellationToken.None);

        failed.ShouldBe(0);
        (await SessionAsync(arranged.SessionId)).State.ShouldBe("working");
    }

    [Test]
    public async Task SweepAsync_WhenTheSessionAlreadyEnded_ShouldLeaveItAsItEnded()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            "UPDATE agent_session SET state = 'completed', ended_at = now(), end_reason = 'completed' WHERE id = @id", new { id = arranged.SessionId });
        _doubles.Clock.Advance(TimeSpan.FromHours(2));

        var failed = await Sweeper.SweepAsync(CancellationToken.None);

        failed.ShouldBe(0);
        (await SessionAsync(arranged.SessionId)).State.ShouldBe("completed");
    }

    [Test]
    public async Task SweepAsync_WhenTheSessionFails_ShouldDropItsPendingDeliveries()
    {
        var arranged = await ArrangeAsync(queueCreated: true);
        await using var arrangeDatabase = await OpenDatabaseAsync();
        // Not due for the delivery service, which also ticks on the fake clock: the sweeper alone ends this session.
        await arrangeDatabase.ExecuteAsync("UPDATE agent_delivery SET next_attempt_at = '2100-01-01T00:00:00Z' WHERE session_id = @id", new { id = arranged.SessionId });
        _doubles.Clock.Advance(TimeSpan.FromMinutes(26));

        await Sweeper.SweepAsync(CancellationToken.None);

        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE session_id = @id", new { id = arranged.SessionId })).ShouldBe("failed");
    }

    [Test]
    public async Task SweepAsync_WhenTheSessionFailsAsUnreachable_ShouldRunTheEndHookOnceForIt()
    {
        var arranged = await ArrangeAsync();
        _doubles.Clock.Advance(TimeSpan.FromMinutes(25));

        await Sweeper.SweepAsync(CancellationToken.None);
        await Sweeper.SweepAsync(CancellationToken.None);

        // The hosted sweep ticks on the same fake clock and may be the one that fails the session, so wait for its hook to land.
        SpinWait.SpinUntil(() => _hooks.Ended.Any(e => e.SessionId == arranged.SessionId), TimeSpan.FromSeconds(5));

        var ended = _hooks.Ended.Where(e => e.SessionId == arranged.SessionId).ToList();
        ended.Count.ShouldBe(1);
        ended[0].State.ShouldBe("failed");
        ended[0].ExternalAgentId.ShouldBe("bc-1");
    }
}
