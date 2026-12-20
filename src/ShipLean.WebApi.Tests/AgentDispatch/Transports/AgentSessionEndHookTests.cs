using System.Globalization;
using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// IAgentSessionEndHooks runs once per end of a session (completed, canceled, failed, stale), however often the notifier is told,
// and a stale session that revives is hooked again the next time it ends.
[TestFixture]
public class AgentSessionEndHookTests : ApiFixture
{
    private readonly RecordingEndHooks _hooks = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IAgentSessionEndHooks>(_hooks);

    private AgentSessionNotifier Notifier => Host.Services.GetRequiredService<AgentSessionNotifier>();

    private async Task ReportAsync(AgentDispatchArrange arranged, Guid sessionId, string type, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(arranged.ConnectionId!.Value, "Relay"),
            new AgentActivityCreate(sessionId, type, body, null, null, null, false, null, null));
    }

    private static Task GoSilentAsync(NpgsqlConnection database, Guid sessionId)
        => database.ExecuteAsync("UPDATE agent_session SET last_activity_at = now() - interval '2 hours' WHERE id = @sessionId", new { sessionId });

    private IReadOnlyList<AgentEndedSession> HooksOf(Guid sessionId) => [.. _hooks.Ended.Where(e => e.SessionId == sessionId)];

    [TestCase("response", "completed")]
    [TestCase("error", "failed")]
    public async Task Notify_WhenTheAgentEndsTheSessionAndTheNotifierIsToldAgain_ShouldHookOnce(string reportType, string state)
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, _, sessionId) = await OpenSessionAsync(database);

        await ReportAsync(arranged, sessionId, reportType, "Done.");
        await Notifier.ChangedAsync(sessionId, state);
        await Notifier.ChangedAsync(sessionId, state);

        var hook = HooksOf(sessionId).ShouldHaveSingleItem();
        (hook.State, hook.ConnectionId).ShouldBe((state, arranged.ConnectionId!.Value));
    }

    [Test]
    public async Task Notify_WhenTheSessionIsCanceledAndTwoInstancesAreToldAtOnce_ShouldHookOnce()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, sessionId) = await OpenSessionAsync(database);
        await database.ExecuteAsync(
            "UPDATE agent_session SET state = 'canceled', ended_at = now(), end_reason = 'canceled', end_detail = NULL, external_agent_id = 'bc-1', external_run_id = 'run-1' WHERE id = @sessionId", new { sessionId });

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Notifier.ChangedAsync(sessionId, "canceled")));

        var hook = HooksOf(sessionId).ShouldHaveSingleItem();
        (hook.State, hook.ExternalAgentId, hook.ExternalRunId).ShouldBe(("canceled", "bc-1", "run-1"));
    }

    [Test]
    public async Task Notify_WhenTheSessionIsStillLive_ShouldNotHook()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, sessionId) = await OpenSessionAsync(database);

        await Notifier.ChangedAsync(sessionId);

        HooksOf(sessionId).ShouldBeEmpty();
    }

    [Test]
    public async Task Sweep_WhenAStaleSessionRevivesAndGoesStaleAgain_ShouldHookEachEnd()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, _, sessionId) = await OpenSessionAsync(database);
        var sweeper = Host.Services.GetRequiredService<AgentStaleSweeper>();
        await GoSilentAsync(database, sessionId);

        await sweeper.SweepAsync(CancellationToken.None);
        await sweeper.SweepAsync(CancellationToken.None);
        HooksOf(sessionId).Select(h => h.State).ShouldBe(["stale"]);

        await ReportAsync(arranged, sessionId, "thought", "Back again.");
        await Notifier.ChangedAsync(sessionId);
        HooksOf(sessionId).Count.ShouldBe(1);
        await GoSilentAsync(database, sessionId);
        await sweeper.SweepAsync(CancellationToken.None);

        HooksOf(sessionId).Select(h => h.State).ShouldBe(["stale", "stale"]);
        (await database.QuerySingleAsync<bool>("SELECT end_hook_at IS NOT NULL FROM agent_session WHERE id = @sessionId", new { sessionId })).ShouldBeTrue();
    }

    [Test]
    public async Task Notify_WhenTheHookTimesOut_ShouldNotThrowToTheCaller()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, _, sessionId) = await OpenSessionAsync(database);
        _hooks.FailNext(new TaskCanceledException("The hook timed out."));

        await ReportAsync(arranged, sessionId, "response", "Done.");

        HooksOf(sessionId).ShouldHaveSingleItem();
        (await database.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @sessionId", new { sessionId })).ShouldBe("completed");
    }

    [Test]
    public async Task Sweep_WhenTheFirstHookTimesOut_ShouldStillHookBothStaleSessions()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, first) = await OpenSessionAsync(database);
        var (_, _, second) = await OpenSessionAsync(database);
        await GoSilentAsync(database, first);
        await GoSilentAsync(database, second);
        _hooks.FailNext(new TaskCanceledException("The hook timed out."));

        await Host.Services.GetRequiredService<AgentStaleSweeper>().SweepAsync(CancellationToken.None);

        HooksOf(first).Count.ShouldBe(1);
        HooksOf(second).Count.ShouldBe(1);
    }

    private async Task<(AgentDispatchArrange Arranged, Guid ItemId, Guid SessionId)> OpenSessionAsync(NpgsqlConnection database)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        using var started = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        return (arranged, item.Id, (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem().Id);
    }
}
