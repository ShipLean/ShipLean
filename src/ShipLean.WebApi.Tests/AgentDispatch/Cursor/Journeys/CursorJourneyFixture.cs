using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// The base of the end-to-end Cursor journeys: the real app on Kestrel over a real database, the real Cursor HTTP client talking to a FakeCursorServer
// on loopback, and the host's clock a FakeTimeProvider that a journey advances to wake the delivery loop (3 s), the run watcher (30 s) and the sweepers.
// The fake answers every create with the canned agent id (CursorWire.AgentId), so a journey names its later Cursor requests by that id, not bc-<session>;
// a class's one server therefore serves one agent at a time, and a journey that starts several counts requests before and after.
internal abstract class CursorJourneyFixture : ApiFixture
{
    protected static readonly TimeSpan DeliveryEvery = TimeSpan.FromSeconds(3);
    protected static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);
    // The run is live and its stream says so, then closes: the reader waits out its reconnect delay on the fake clock, so a 30 s watcher tick cannot
    // finish the session behind a journey's back (the canned stream ends FINISHED).
    protected const string StillRunning = ": ping\n\nevent: status\ndata: {\"status\":\"RUNNING\"}\n\n";

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    // The clock starts at the real time: rows the app writes with the database's now() (a delivery's due time) are then due on it as in production.
    protected FakeTimeProvider Clock { get; } = new(TimeProvider.System.GetUtcNow());

    protected FakeCursorServer Cursor { get; private set; } = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
        AddDoubles(services);
    };

    // More doubles a journey needs on the host, beside the clock.
    protected virtual void AddDoubles(IServiceCollection services)
    {
    }

    protected override async Task BeforeHostStartAsync() => Cursor = await FakeCursorServer.StartAsync();

    protected override async Task AfterHostStopAsync() => await Cursor.DisposeAsync();

    // A project on a cursor-cloud connection that points at the fake server, plus one item with no session yet to start an agent on.
    protected async Task<(CursorDispatchArrange Arranged, Guid ItemId)> ArrangeAsync(CursorConnectionSettings? settings = null)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, (settings ?? new CursorConnectionSettings()) with { ApiOrigin = Cursor.Url });
        // The arrange's own session is not the journey's: it ends, so the project's live-session count and the item stay out of the way.
        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed', ended_at = now() WHERE id = @id", new { id = arranged.SessionId });
        var item = await arranged.Project.CreateItemAsync(Api);
        return (arranged, item.Id);
    }

    protected async Task<Guid> StartAgentAsync(Guid itemId)
    {
        using var response = await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return Guid.Parse(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["sessionId"]!.GetValue<string>());
    }

    protected async Task<JsonNode> SessionReadAsync(Guid itemId, Guid sessionId)
    {
        using var response = await Api.GetAsync($"api/work-items/{itemId}/agent-sessions");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var panel = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        return panel["sessions"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == sessionId.ToString())!;
    }

    protected async Task<string> StateAsync(Guid sessionId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @sessionId", new { sessionId });
    }

    // One pass of the delivery loop (the test host runs without its own timer loop): every delivery due on the clock is sent, and none may be left pending.
    protected async Task DeliverAsync(Guid sessionId)
    {
        CatchUpWithTheDatabase();
        Clock.Advance(DeliveryEvery);
        using var bound = new CancellationTokenSource(Wait);
        await Host.Services.GetRequiredService<AgentDeliverer>().RunDueAsync(bound.Token);
        await using var database = await OpenDatabaseAsync();
        var pending = await database.QueryAsync<(int Seq, int Attempts, string? Error)>(
            "SELECT seq, attempts, last_error FROM agent_delivery WHERE session_id = @sessionId AND status = 'pending'", new { sessionId });
        pending.ShouldBeEmpty();
    }

    // A delivery is due at the database's now() when it is queued, which can be later than the fake clock has moved since the fixture was built: the clock
    // never runs behind the real time at which the app wrote its rows, so what the app wrote is due on it.
    protected void CatchUpWithTheDatabase()
    {
        var real = TimeProvider.System.GetUtcNow();
        if (Clock.GetUtcNow() < real)
        {
            Clock.SetUtcNow(real);
        }
    }

    // Waits for a condition that a background loop makes true: the database or the fake is asked again each time, never a sleep, and the wait ends with its bound.
    protected static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var bound = new CancellationTokenSource(Wait);
        while (!await condition())
        {
            await Task.Delay(Poll, bound.Token);
        }
    }

    protected IReadOnlyList<FakeCursorServer.ReceivedCursorRequest> RequestsFor(string route, string agentId)
        => [.. Cursor.Received.Where(r => r.Route == route && r.Path.StartsWith($"/v1/agents/{agentId}", StringComparison.Ordinal))];

    // The create ShipLean sent for a session: its own agent id (bc-<session>) is in the body.
    protected FakeCursorServer.ReceivedCursorRequest CreateOf(Guid sessionId)
        => Cursor.Received.Single(r => r.Route == CursorWire.CreateAgent && r.Body.Contains($"bc-{sessionId}", StringComparison.Ordinal));
}
