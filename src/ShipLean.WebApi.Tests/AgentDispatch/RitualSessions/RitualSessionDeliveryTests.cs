using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Events;
using ShipLean.WebApi.Tests.Instance.AgentConnections;

namespace ShipLean.WebApi.Tests.AgentDispatch.RitualSessions;

// Nothing between a session and the agent assumes a work item: a ritual's session is delivered, fails after its last attempt, is canceled when Stop
// goes unanswered, and goes stale, each announced to the ritual.
[TestFixture]
public class RitualSessionDeliveryTests : RitualSessionFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private FakeTimeProvider _clock = null!;
    private StubReceiver _receiver = null!;

    [SetUp]
    public async Task Arrange()
    {
        _clock = new FakeTimeProvider(Start);
        _receiver = new StubReceiver();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE agent_delivery SET status = 'failed', last_error = 'Set aside by a test.' WHERE status = 'pending'");
    }

    [TearDown]
    public void DisposeReceiver() => _receiver.Dispose();

    private AgentDeliverer Deliverer()
        => new(
            Host.Services.GetRequiredService<NpgsqlDataSource>(),
            Host.Services.GetRequiredService<IAgentConnections>(),
            new StubHttpClientFactory(_receiver.Client()),
            Host.Services.GetRequiredService<AgentSessionNotifier>(),
            Host.Services.GetRequiredService<IAgentDeliveryAttempts>(),
            _clock,
            NullLogger<AgentDeliverer>.Instance);

    private static Task QueueCreatedAsync(NpgsqlConnection database, Guid sessionId)
        => database.ExecuteAsync(
            """
            INSERT INTO agent_delivery (id, session_id, seq, action, body, next_attempt_at, status, created_at)
            VALUES (@id, @sessionId, 1, 'created', '{"action":"created","type":"AgentSessionEvent"}'::jsonb, @Start, 'pending', @Start)
            """,
            new { id = Guid.NewGuid(), sessionId, Start });

    private static Task<string> DeliveryStatusAsync(NpgsqlConnection database, Guid sessionId)
        => database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE session_id = @sessionId", new { sessionId });

    [Test]
    public async Task RunDue_OnARitualSession_ShouldDeliverItsCreated()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "submitted");
        await QueueCreatedAsync(database, run.SessionId);

        await Deliverer().RunDueAsync(CancellationToken.None);

        _receiver.Requests.ShouldHaveSingleItem();
        (await DeliveryStatusAsync(database, run.SessionId)).ShouldBe("sent");
    }

    [Test]
    public async Task RunDue_WhenARitualSessionsCreatedFailsTwice_ShouldFailTheSessionAndAnnounceIt()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "submitted");
        await QueueCreatedAsync(database, run.SessionId);
        _receiver.Then(HttpStatusCode.BadGateway, HttpStatusCode.BadGateway);
        var deliverer = Deliverer();

        await deliverer.RunDueAsync(CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await deliverer.RunDueAsync(CancellationToken.None);

        (await StateAsync(database, run.SessionId)).ShouldBe("failed");
        (await database.QuerySingleAsync<string>("SELECT end_reason FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldBe(AgentEndReasons.DeliveryFailed);
        (await DeliveryStatusAsync(database, run.SessionId)).ShouldBe("failed");
        Published.OfType<RitualChanged>().Count(e => e.RitualId == run.RitualId).ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task CancelUnansweredStops_OnARitualSession_ShouldCancelItAfterTenMinutes()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = @Start WHERE id = @id", new { id = run.SessionId, Start });
        var deliverer = Deliverer();

        _clock.Advance(TimeSpan.FromMinutes(10));
        var canceled = await deliverer.CancelUnansweredStopsAsync(CancellationToken.None);

        canceled.ShouldBe(1);
        (await StateAsync(database, run.SessionId)).ShouldBe("canceled");
        Published.OfType<RitualChanged>().Count(e => e.RitualId == run.RitualId).ShouldBe(1);
    }

    [Test]
    public async Task Sweep_OfAQuietRitualSession_ShouldMakeItStaleAndAnnounceIt()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, at: Start);
        _clock.Advance(TimeSpan.FromMinutes(31));

        var swept = await new AgentStaleSweeper(
            Host.Services.GetRequiredService<NpgsqlDataSource>(), Host.Services.GetRequiredService<AgentSessionNotifier>(), _clock).SweepAsync(CancellationToken.None);

        swept.ShouldBeGreaterThan(0);
        (await StateAsync(database, run.SessionId)).ShouldBe("stale");
        Published.OfType<RitualChanged>().Count(e => e.RitualId == run.RitualId).ShouldBe(1);
    }
}
