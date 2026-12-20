using System.Collections.Concurrent;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Reads each live Cursor session's run and shows it in the Agent panel (design section 4). Every 30 seconds a pass starts a reader for each live
// session on a cursor-cloud connection that has a run id (a session whose create got a 409 has none: it is skipped and goes stale, D17); a reader that
// ends (the run finished, the stream could not be kept, an instance restarted) is started again by a later pass while the session is live.
// One reader per session across instances: it holds a Postgres advisory lock on a connection of its own for as long as it reads, which the database
// releases if the instance dies. Per event it writes at most one activity and moves the session's last activity (the column the stale sweeper reads), so
// a running agent is never swept stale (D10); while it holds an open stream for a RUNNING run a timer moves it at least every 5 minutes, because the
// client reconnects a silent stream after 90 seconds and yields no keep-alives.
// The run's end is written through IAgentReports (the response completes the session, the error fails it) only while the session is live, and its usage goes
// on the session first. A run Cursor still has not started after 15 minutes is cancelled and the session fails. A refusal or a lost stream ends nothing:
// the reader returns and a later pass opens it again.
public sealed class CursorRunWatcher(
    NpgsqlDataSource dataSource, IServiceScopeFactory scopes, ICursorAgentsApi api, ICursorIdentity identity, IAgentConnections connections,
    CursorUsageWriter usage, TimeProvider time, ILogger<CursorRunWatcher> logger) : BackgroundService
{
    private const string RunningStatus = "RUNNING";
    private const string Lease = "SELECT pg_try_advisory_lock(hashtextextended(@key, 0))";
    private const string Unlease = "SELECT pg_advisory_unlock(hashtextextended(@key, 0))";

    private const string Candidates =
        $"""
        SELECT s.id FROM agent_session s JOIN agent_connection c ON c.id = s.connection_id
        WHERE c.type = 'cursor-cloud' AND s.external_agent_id IS NOT NULL AND s.external_run_id IS NOT NULL AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    private const string Load =
        $"""
        SELECT s.connection_id AS ConnectionId, s.created_by AS CreatedBy, s.external_agent_id AS AgentId, s.external_run_id AS RunId, s.run_started_at AS RunStartedAt
        FROM agent_session s JOIN agent_connection c ON c.id = s.connection_id
        WHERE s.id = @sessionId AND c.type = 'cursor-cloud' AND s.external_agent_id IS NOT NULL AND s.external_run_id IS NOT NULL AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    private const string IsLive = $"SELECT EXISTS (SELECT 1 FROM agent_session WHERE id = @sessionId AND state IN {AgentSessionLiveStates.Sql})";

    private const string Touch = $"UPDATE agent_session SET last_activity_at = @now WHERE id = @sessionId AND state IN {AgentSessionLiveStates.Sql} AND last_activity_at < @now";

    public static readonly TimeSpan PassEvery = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan TickEvery = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan KeepAliveEvery = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan StartingLimit = TimeSpan.FromMinutes(15);

    private static readonly HashSet<string> Terminal = new(["FINISHED", "ERROR", "CANCELLED"], StringComparer.Ordinal);

    private readonly ConcurrentDictionary<Guid, Task> _reading = new();

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        Task started;
        using (ExecutionContext.SuppressFlow())
        {
            started = base.StartAsync(cancellationToken);
        }

        return started;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PassEvery, time);
        try
        {
            do
            {
                await PassAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping: the readers stop with the same token.
        }

        await Task.WhenAll(_reading.Values);
    }

    private async Task PassAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(stoppingToken);
            var ids = await connection.QueryAsync<Guid>(new CommandDefinition(Candidates, cancellationToken: stoppingToken));
            foreach (var id in ids.Where(id => !_reading.ContainsKey(id)))
            {
                _reading[id] = ReadInBackgroundAsync(id, stoppingToken);
            }
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "The Cursor run watcher pass failed");
        }
    }

    private async Task ReadInBackgroundAsync(Guid sessionId, CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            await ReadAsync(sessionId, stoppingToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Reading the Cursor run of agent session {SessionId} failed", sessionId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
        finally
        {
            _reading.TryRemove(sessionId, out _);
        }
    }

    // Reads the session's run until it ends or the token is cancelled. Returns at once when another reader holds the session, or when the session is not a live
    // cursor session with a run.
    public async Task ReadAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await using var lease = await TryLeaseAsync(sessionId, cancellationToken);
        if (lease is null)
        {
            return;
        }

        await using var database = await dataSource.OpenConnectionAsync(cancellationToken);
        var session = await database.QuerySingleOrDefaultAsync<SessionRow>(new CommandDefinition(Load, new { sessionId }, cancellationToken: cancellationToken));
        var connection = session is null ? null : await connections.GetAsync(session.ConnectionId, cancellationToken);
        if (session is null || connection?.Cursor is null)
        {
            return;
        }

        await ReadRunAsync(sessionId, session, connection, cancellationToken);
    }

    private async Task ReadRunAsync(Guid sessionId, SessionRow session, AgentConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            var bearer = await identity.BearerForAsync(connection, session.CreatedBy, cancellationToken);
            var run = new Watched(
                sessionId, session.AgentId, session.RunId, new AgentReporter(connection.Id, connection.Name), new CursorCall(connection.Cursor!.ApiOrigin, bearer),
                [connection.ApiKey, bearer], session.RunStartedAt ?? time.GetUtcNow(), time.GetUtcNow());
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var ticking = TickAsync(run, stop);
            try
            {
                await StreamAsync(run, connection, session, stop.Token);
            }
            finally
            {
                await stop.CancelAsync();
                await ticking;
            }
        }
        catch (CursorIdentityException refused)
        {
            logger.LogWarning(refused, "Cursor would not give a bearer to read the run of agent session {SessionId}", sessionId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped from outside.
        }
    }

    private async Task StreamAsync(Watched run, AgentConnection connection, SessionRow session, CancellationToken stop)
    {
        try
        {
            if (await CheckStartingAsync(run, stop))
            {
                return;
            }

            await foreach (var runEvent in api.StreamRunAsync(run.Call, run.AgentId, run.RunId, stop))
            {
                if (await HandleAsync(run, runEvent, stop))
                {
                    return;
                }
            }
        }
        catch (CursorApiException refused)
        {
            // Nothing here ends the session: a refusal or a stream that kept closing is tried again by a later pass, and a session that stays silent goes stale.
            if (refused.Status == 401)
            {
                await identity.InvalidateAsync(connection.Id, session.CreatedBy);
            }

            logger.LogWarning(refused, "The Cursor run stream of agent session {SessionId} stopped", run.SessionId);
            await FallBackToRunAsync(run, stop);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The reader was stopped, or the starting check ended the run.
        }
    }

    // True when the run has ended and reading is done.
    private async Task<bool> HandleAsync(Watched run, CursorRunEvent runEvent, CancellationToken stop)
    {
        await TouchAsync(run, stop);
        var clean = runEvent with { Text = runEvent.Text is null ? null : CursorSessionEnd.SafeText(runEvent.Text, [.. run.Secrets]) };
        if (clean.Kind != "status" || clean.Status == RunningStatus)
        {
            run.Running = true;
        }

        switch (clean.Kind)
        {
            case "response":
                run.Response = CursorRunMap.Limit(clean.Text) ?? run.Response;
                return false;
            case "error":
                run.Error = CursorRunMap.Limit(clean.Text) ?? run.Error;
                return false;
            case "status" when clean.Status is { } status && Terminal.Contains(status):
                await EndAsync(run, status, stop);
                return true;
            default:
                return CursorRunMap.Progress(run.SessionId, run.RunId, clean) is { } activity && !await WriteAsync(run, activity, stop);
        }
    }

    private async Task EndAsync(Watched run, string status, CancellationToken stop, string? summary = null)
    {
        await usage.StoreAsync(run.Call, run.SessionId, run.AgentId, run.RunId, stop);
        if (status == "CANCELLED")
        {
            // Stop cancelled the run and ends its session itself; a run cancelled in Cursor leaves the session to go stale.
            return;
        }

        var text = status == "FINISHED" ? run.Response : run.Error;
        text ??= summary is null ? await SummaryAsync(run, stop) : CursorRunMap.Limit(CursorSessionEnd.SafeText(summary, [.. run.Secrets]));
        await WriteTerminalAsync(run, status == "FINISHED" ? CursorRunMap.Finished(run.SessionId, run.RunId, text) : CursorRunMap.Errored(run.SessionId, run.RunId, text), stop);
    }

    // The stream is gone, but the run may have ended meanwhile: ask for it once (design section 4). A run still going is left for a later pass to read again.
    private async Task FallBackToRunAsync(Watched run, CancellationToken stop)
    {
        try
        {
            var state = await api.GetRunAsync(run.Call, run.AgentId, run.RunId, stop);
            if (Terminal.Contains(state.Status))
            {
                await EndAsync(run, state.Status, stop, state.Summary);
            }
        }
        catch (CursorApiException refused)
        {
            logger.LogWarning(refused, "Could not ask Cursor for the run of agent session {SessionId}", run.SessionId);
        }
    }

    private async Task<string?> SummaryAsync(Watched run, CancellationToken stop)
    {
        try
        {
            var summary = (await api.GetRunAsync(run.Call, run.AgentId, run.RunId, stop)).Summary;
            return summary is null ? null : CursorRunMap.Limit(CursorSessionEnd.SafeText(summary, [.. run.Secrets]));
        }
        catch (CursorApiException)
        {
            return null;
        }
    }

    // Every terminal write is for a session that is still live; one that Stop, a sweep or the other end got to first keeps its state and its one finish.
    private async Task WriteTerminalAsync(Watched run, AgentActivityCreate create, CancellationToken stop)
    {
        await using var database = await dataSource.OpenConnectionAsync(stop);
        if (await database.ExecuteScalarAsync<bool>(new CommandDefinition(IsLive, new { sessionId = run.SessionId }, cancellationToken: stop)))
        {
            await WriteAsync(run, create, stop);
        }
    }

    // False when the session has ended since: nothing is written and the reader is done.
    private async Task<bool> WriteAsync(Watched run, AgentActivityCreate create, CancellationToken stop)
    {
        await using var scope = scopes.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(run.Reporter, create, stop);
            return true;
        }
        catch (ApiException ended) when (ended.Code == ApiErrorCodes.Validation)
        {
            logger.LogDebug(ended, "Agent session {SessionId} ended before its Cursor activity could be written", run.SessionId);
            return false;
        }
    }

    private async Task TouchAsync(Watched run, CancellationToken stop)
    {
        var now = time.GetUtcNow();
        run.LastTouch = now;
        await using var database = await dataSource.OpenConnectionAsync(stop);
        await database.ExecuteAsync(new CommandDefinition(Touch, new { sessionId = run.SessionId, now }, cancellationToken: stop));
    }

    // While the stream is open: keeps a RUNNING run's session live, and stops one that never started.
    private async Task TickAsync(Watched run, CancellationTokenSource stop)
    {
        using var timer = new PeriodicTimer(TickEvery, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stop.Token))
            {
                if (run.Running)
                {
                    if (time.GetUtcNow() - run.LastTouch >= KeepAliveEvery)
                    {
                        await TouchAsync(run, stop.Token);
                    }
                }
                else if (await CheckStartingAsync(run, stop.Token))
                {
                    await stop.CancelAsync();
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The read is over.
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "The Cursor run timer of agent session {SessionId} failed", run.SessionId);
        }
    }

    // A run that is neither running nor ended 15 minutes after it was started is cancelled, and its session fails with a plain reason. True when it did that.
    private async Task<bool> CheckStartingAsync(Watched run, CancellationToken stop)
    {
        if (run.Running || time.GetUtcNow() - run.StartedAt < StartingLimit)
        {
            return false;
        }

        CursorRun state;
        try
        {
            state = await api.GetRunAsync(run.Call, run.AgentId, run.RunId, stop);
        }
        catch (CursorApiException refused)
        {
            logger.LogWarning(refused, "Could not ask Cursor how the run of agent session {SessionId} is starting", run.SessionId);
            return false;
        }

        if (state.Status == RunningStatus)
        {
            run.Running = true;
            return false;
        }

        if (Terminal.Contains(state.Status))
        {
            return false;
        }

        try
        {
            await CursorSessionEnd.CancelRunAsync(api, run.Call, run.AgentId, run.RunId, stop);
        }
        catch (CursorApiException refused)
        {
            logger.LogWarning(refused, "Could not cancel the run of agent session {SessionId} that never started", run.SessionId);
        }

        await WriteTerminalAsync(run, CursorRunMap.NeverStarted(run.SessionId, run.RunId), stop);
        return true;
    }

    private async Task<ReadLease?> TryLeaseAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var key = $"cursor-run-watch:{sessionId}";
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Lease, new { key }, cancellationToken: cancellationToken)))
        {
            return new ReadLease(connection, key);
        }

        await connection.DisposeAsync();
        return null;
    }

    private sealed class Watched(
        Guid sessionId, string agentId, string runId, AgentReporter reporter, CursorCall call, IReadOnlyList<string?> secrets, DateTimeOffset startedAt, DateTimeOffset lastTouch)
    {
        public Guid SessionId { get; } = sessionId;

        public string AgentId { get; } = agentId;

        public string RunId { get; } = runId;

        public AgentReporter Reporter { get; } = reporter;

        public CursorCall Call { get; } = call;

        public IReadOnlyList<string?> Secrets { get; } = secrets;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public DateTimeOffset LastTouch { get; set; } = lastTouch;

        public bool Running { get; set; }

        public string? Response { get; set; }

        public string? Error { get; set; }
    }

    private sealed class ReadLease(NpgsqlConnection connection, string key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Unlease, new { key }));
            await connection.DisposeAsync();
        }
    }

    private sealed record SessionRow(Guid ConnectionId, Guid CreatedBy, string AgentId, string RunId, DateTimeOffset? RunStartedAt);
}
