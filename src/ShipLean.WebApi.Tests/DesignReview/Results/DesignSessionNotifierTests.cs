using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// SHIP-2612: every way a design session changes other than the agent's own activity (a stale sweep, a Stop, a delivery that runs out of tries) moves the design's batch row on the page's
// next read, so AgentSessionNotifier tells open pages with DesignReviewChanged(Batch).
[TestFixture]
[NonParallelizable]
public class DesignSessionNotifierTests : DesignResultsFixture
{
    private int Raised(string name) => DesignEvents(name).Count(e => e.Change == DesignReviewChange.Batch);

    [Test]
    public async Task StaleSweep_OfAWorkingDesignSession_ShouldRaiseTheBatchEvent()
    {
        var working = await StartWorkingAsync(1);
        await ScalarAsync<int>(
            "WITH u AS (UPDATE agent_session SET state = 'working', last_activity_at = now() - interval '2 hours' WHERE id = @session RETURNING 1) SELECT count(*)::int FROM u", new { session = working.Session });
        var before = Raised(working.Name);

        await Host.Services.GetRequiredService<AgentStaleSweeper>().SweepAsync(CancellationToken.None);

        Raised(working.Name).ShouldBe(before + 1);
        DesignEvents(working.Name)[^1].WorkItemId.ShouldBe(SeedIds.DesignReview.Feature);
    }

    [Test]
    public async Task Activity_OfAWorkingDesignSession_ShouldRaiseNoBatchEvent([Values("thought")] string type)
    {
        var working = await StartWorkingAsync(1);
        await ScalarAsync<int>("WITH u AS (UPDATE agent_session SET state = 'working' WHERE id = @session RETURNING 1) SELECT count(*)::int FROM u", new { session = working.Session });
        var before = DesignEvents(working.Name).Count;

        await ReportAsync(working.Session, type, "Looking at the page");

        (await SessionStateAsync(working.Session)).ShouldBe("working");
        DesignEvents(working.Name).Count.ShouldBe(before);
    }

    [Test]
    public async Task Notifier_WhenAWorkingDesignSessionIsBeingStopped_ShouldRaiseTheBatchEvent()
    {
        var working = await StartWorkingAsync(1);
        await ScalarAsync<int>("WITH u AS (UPDATE agent_session SET state = 'working', stop_requested_at = now() WHERE id = @session RETURNING 1) SELECT count(*)::int FROM u", new { session = working.Session });
        var before = Raised(working.Name);
        await using var scope = Host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AgentSessionNotifier>().ChangedAsync(working.Session);

        Raised(working.Name).ShouldBe(before + 1);
    }

    [Test]
    public async Task ReplyHook_ShouldRaiseItsOwnBatchEventWithoutTheNotifier()
    {
        var working = await StartWorkingAsync(1);
        var before = Raised(working.Name);
        await using var scope = Host.Services.CreateAsyncScope();

        // Called straight, so no AgentSessionNotifier event can be what satisfies this.
        await scope.ServiceProvider.GetRequiredService<IDesignAgentResults>().ActivityAsync(working.Session, "error", "The agent's session failed", CancellationToken.None);

        Raised(working.Name).ShouldBe(before + 1);
    }

    [Test]
    public async Task Stop_OfADesignSession_ShouldRaiseTheBatchEvent()
    {
        var working = await StartWorkingAsync(1);
        var before = Raised(working.Name);
        await using var scope = Host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AgentPrompter>().StopDesignAsync(SeedIds.DesignReview.Feature, working.Session, SeedIds.Users.Joel, CancellationToken.None);

        Raised(working.Name).ShouldBe(before + 1);
    }

    [Test]
    public async Task FailedDelivery_OfADesignSession_ShouldRaiseTheBatchEvent()
    {
        var working = await StartWorkingAsync(1);
        var start = TimeProvider.System.GetUtcNow();
        await ScalarAsync<int>(
            """
            WITH d AS (INSERT INTO agent_delivery (id, session_id, seq, action, body, attempts, next_attempt_at, status, created_at)
            VALUES (gen_random_uuid(), @session, 1, 'created', '{}'::jsonb, 0, @start, 'pending', @start) RETURNING 1) SELECT count(*)::int FROM d
            """,
            new { session = working.Session, start });
        var before = Raised(working.Name);
        var clock = new FakeTimeProvider(start);
        using var receiver = new StubReceiver().Then(HttpStatusCode.BadGateway, HttpStatusCode.BadGateway);
        using var relay = receiver.Client();
        var deliverer = new AgentDeliverer(
            Host.Services.GetRequiredService<NpgsqlDataSource>(), Host.Services.GetRequiredService<IAgentConnections>(), new StubHttpClientFactory(relay),
            Host.Services.GetRequiredService<AgentSessionNotifier>(), Host.Services.GetRequiredService<IAgentDeliveryAttempts>(), clock, NullLogger<AgentDeliverer>.Instance);

        await deliverer.RunDueAsync(CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(1));
        await deliverer.RunDueAsync(CancellationToken.None);

        (await SessionStateAsync(working.Session)).ShouldBe("failed");
        Raised(working.Name).ShouldBeGreaterThan(before);
    }
}
