using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Usage;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

// The base of the Cursor run watcher tests: one host per class with the fake Cursor API and the shared clock, and the real CursorRunWatcher.
// A test scripts the fake's stream, run and usage for the session it arranged (its agent id is its own) and reads the run with ReadAsync.
internal abstract class CursorWatchFixture : ApiFixture
{
    protected static readonly TimeSpan Wait = TimeSpan.FromSeconds(20);

    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    protected CursorDispatchArrange.Doubles Doubles { get; } = new(Start);

    protected override Action<IServiceCollection>? ConfigureTestServices => Doubles.Services;

    protected CursorRunWatcher Watcher => Host.Services.GetRequiredService<CursorRunWatcher>();

    protected async Task<CursorDispatchArrange> ArrangeAsync(string state = "working", string? runId = "run-1", TimeSpan? startedAgo = null, string? agentId = "bc-watch")
    {
        await using var database = await OpenDatabaseAsync();
        var now = Doubles.Clock.GetUtcNow();
        var arranged = await CursorDispatchArrange.CreateAsync(
            database, Api, Host.Services, new CursorConnectionSettings(), state, agentId, runId, now - (startedAgo ?? TimeSpan.Zero));
        // The agent has called ShipLean: the unreachable sweeper (25 minutes on this clock) must not fail sessions whose tests advance the clock far.
        await database.ExecuteAsync("UPDATE agent_session SET last_activity_at = @now, agent_contacted_at = @now WHERE id = @id", new { id = arranged.SessionId, now });
        return arranged;
    }

    protected async Task ReadAsync(CursorDispatchArrange arranged)
    {
        using var bound = new CancellationTokenSource(Wait);
        await Watcher.ReadAsync(arranged.SessionId, bound.Token);
    }

    protected async Task<(string State, string? Reason, string? Detail)> SessionAsync(CursorDispatchArrange arranged)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(string, string?, string?)>(
            "SELECT state, end_reason, end_detail FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
    }

    protected async Task<IReadOnlyList<(string Type, string? Body, string? Action)>> ActivitiesAsync(CursorDispatchArrange arranged)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<(string, string?, string?)>(
            "SELECT type, body, action FROM agent_activity WHERE session_id = @id ORDER BY type, body, action", new { id = arranged.SessionId })];
    }

    protected async Task<DateTimeOffset> LastActivityAsync(NpgsqlConnection database, CursorDispatchArrange arranged)
        => await database.QuerySingleAsync<DateTimeOffset>("SELECT last_activity_at FROM agent_session WHERE id = @id", new { id = arranged.SessionId });

    // Waits for a condition the reader makes true on its own task: the database is asked again each time, never a sleep, and the wait ends with the test.
    protected static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var bound = new CancellationTokenSource(Wait);
        while (!await condition())
        {
            bound.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    protected IReadOnlyList<CursorApiCall> CallsFor(string method, string agentId)
        => [.. Doubles.Api.CallsTo(method).Where(c => c.Arguments.Count > 0 && c.Arguments[0] is string id && id == agentId)];

    private const string DropFunction = "DROP FUNCTION IF EXISTS watch_test_fn() CASCADE";

    // Runs a test step with a trigger the test defines (a CREATE FUNCTION watch_test_fn() statement and the CREATE TRIGGER that calls it): it fires when the reader
    // writes, which lets a test change the session at the moment between the reader's check and its write. Dropping the function drops the trigger.
    // The function has a fixed name and the trigger applies to the whole database: that is safe only because each test class has its own database and runs its
    // tests one at a time.
    protected async Task WithTriggerAsync(string createFunction, string createTrigger, Func<Task> act)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(createFunction);
        await database.ExecuteAsync(createTrigger);
        try
        {
            await act();
        }
        finally
        {
            await database.ExecuteAsync(DropFunction);
        }
    }

    // True while some instance holds the watcher's leader lock in this database (pg_locks, the key the watcher hashes).
    protected async Task<bool> LeaderHeldAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS (SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                AND ((classid::bigint << 32) | objid::bigint) = hashtextextended('cursor-run-watcher', 0))
            """);
    }

    // When the watcher's candidates query last ran on any connection (its text stays in pg_stat_activity), so a test can tell that a pass has happened.
    protected async Task<DateTimeOffset?> LastPassAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<DateTimeOffset?>(
            "SELECT max(query_start) FROM pg_stat_activity WHERE pid <> pg_backend_pid() AND query LIKE '%s.external_run_id AS RunId%' AND datname = current_database()");
    }

    protected int Finishes() => ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events.Count(e => e.Name == UsageEventNames.AgentSessionFinished);

    protected static CursorRunEvent Status(string status) => new("status", null, status);
}
