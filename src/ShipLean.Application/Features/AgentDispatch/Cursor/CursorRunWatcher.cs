using System.Collections.Concurrent;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Reads each live Cursor session's run and shows it in the Agent panel (design section 4). Every 30 seconds a pass starts a reader for each live
// session on a cursor-cloud connection that has a run id (a session whose create got a 409 has none: it is skipped and goes stale, D17); a reader that
// ends (the run finished, the stream could not be kept, an instance restarted) is started again by a later pass while the session is live.
// One instance reads at a time: the leader holds one Postgres advisory lock on an unpooled connection of its own that the database ends within a minute if the
// instance dies (the way backup leases do), checks it on every pass, and cancels its readers if it loses it; within an instance there is one reader per session. Per event it writes at most one activity and moves the session's last activity (the column the stale sweeper reads), so
// a running agent is never swept stale (D10); while it holds an open stream for a RUNNING run a timer moves it at least every 5 minutes, because the
// client reconnects a silent stream after 90 seconds and yields no keep-alives.
// The run's end is written through IAgentReports (the response completes the session, the error fails it) only while the session is live and still on that run,
// and its usage goes on the session first. A run cancelled inside Cursor ends the session canceled with one conditional UPDATE (D21), and a run seen ended is not read again. A run Cursor still has not started after 15 minutes is cancelled and the session fails. A refusal or a lost stream ends nothing:
// the reader returns and a later pass opens it again.
public sealed class CursorRunWatcher(
    NpgsqlDataSource dataSource, IConfiguration configuration, IServiceScopeFactory scopes, ICursorAgentsApi api, ICursorIdentity identity, IAgentConnections connections,
    AgentSessionNotifier notifier, CursorUsageWriter usage, TimeProvider time, ILogger<CursorRunWatcher> logger) : BackgroundService
{
    private const string RunningStatus = "RUNNING";
    private const string LeaderKey = "cursor-run-watcher";
    private const string TakeLeader = "SELECT pg_try_advisory_lock(hashtextextended(@key, 0))";
    private const string CheckLeader = "SELECT 1";

    // The server ends a lease session idle for 60 s, so a host that vanishes without closing its socket frees the lock within a minute; a pass checks every 30 s.
    private const string LeaseSessionOptions = "-c idle_session_timeout=60000";

    private const string Candidates =
        $"""
        SELECT s.id AS Id, s.external_run_id AS RunId FROM agent_session s JOIN agent_connection c ON c.id = s.connection_id
        WHERE c.type = 'cursor-cloud' AND s.external_agent_id IS NOT NULL AND s.external_run_id IS NOT NULL AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    private const string Load =
        $"""
        SELECT s.connection_id AS ConnectionId, s.created_by AS CreatedBy, s.external_agent_id AS AgentId, s.external_run_id AS RunId, s.run_started_at AS RunStartedAt
        FROM agent_session s JOIN agent_connection c ON c.id = s.connection_id
        WHERE s.id = @sessionId AND c.type = 'cursor-cloud' AND s.external_agent_id IS NOT NULL AND s.external_run_id IS NOT NULL AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    private const string IsLive = $"SELECT EXISTS (SELECT 1 FROM agent_session WHERE id = @sessionId AND external_run_id = @runId AND state IN {AgentSessionLiveStates.Sql})";

    // Cursor ended the run (Stop ends its own session first and finds nothing here): one conditional UPDATE, so only the writer that changed a row notifies.
    private const string EndCancelled =
        $"""
        WITH ended AS (
            UPDATE agent_session SET state = 'canceled', ended_at = @now, end_reason = @reason, end_detail = @detail
            WHERE id = @sessionId AND external_run_id = @runId AND state IN {AgentSessionLiveStates.Sql}
            RETURNING id),
        dropped AS (
            UPDATE agent_delivery d SET status = 'failed', claimed_until = NULL, last_error = 'The session was canceled.'
            FROM ended WHERE d.session_id = ended.id AND d.status = 'pending')
        SELECT id FROM ended
        """;

    // Stop keeps its own NULL detail, so the Agent panel can tell who cancelled the run.
    private const string CancelledDetail = "Cursor cancelled the run.";

    private const string Touch = $"UPDATE agent_session SET last_activity_at = @now WHERE id = @sessionId AND state IN {AgentSessionLiveStates.Sql} AND last_activity_at < @now";

    public static readonly TimeSpan PassEvery = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan TickEvery = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan KeepAliveEvery = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan StartingLimit = TimeSpan.FromMinutes(15);

    private static readonly HashSet<string> Terminal = new(["FINISHED", "ERROR", "CANCELLED"], StringComparer.Ordinal);

    private readonly ConcurrentDictionary<Guid, Task> _reading = new();
    private readonly ConcurrentDictionary<Guid, string> _ended = new();

    private Leadership? _leader;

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
                await LeadAndPassAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping: the readers stop with the same token.
        }
        finally
        {
            await LoseLeadershipAsync();
        }

        await Task.WhenAll(_reading.Values);
    }

    // One tick: keeps or takes the leader lock, and only the leader runs a pass.
    // Only the lease check decides leadership: a pass that fails (a blip in the candidates query) is logged and the open readers carry on.
    private async Task LeadAndPassAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (_leader is not null && !await _leader.IsAliveAsync(logger, stoppingToken))
            {
                await LoseLeadershipAsync();
            }

            _leader ??= await TryLeadAsync(stoppingToken);
            if (_leader is not null)
            {
                await PassAsync(_leader.Token);
            }
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "The Cursor run watcher pass failed");
        }
    }

    private async Task<Leadership?> TryLeadAsync(CancellationToken stoppingToken)
    {
        var connection = new NpgsqlConnection(LeaseConnectionString());
        try
        {
            await connection.OpenAsync(stoppingToken);
            if (await connection.ExecuteScalarAsync<bool>(new CommandDefinition(TakeLeader, new { key = LeaderKey }, cancellationToken: stoppingToken)))
            {
                return new Leadership(connection, stoppingToken);
            }
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        await connection.DisposeAsync();
        return null;
    }

    // The app's connection string, pinned to UTC as every session is, with pooling off and the idle timeout.
    private string LeaseConnectionString()
        => new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(configuration[DatabaseServices.ConnectionKey]
            ?? throw new InvalidOperationException($"{DatabaseServices.ConnectionKey} is not set."))) { Pooling = false, Options = LeaseSessionOptions }.ConnectionString;

    // Cancels the readers and closes the lease connection, which frees the lock.
    private async Task LoseLeadershipAsync()
    {
        var leader = _leader;
        _leader = null;
        if (leader is not null)
        {
            await leader.DisposeAsync();
        }
    }

    private async Task PassAsync(CancellationToken leadership)
    {
        IReadOnlyList<Candidate> candidates;
        await using (var connection = await dataSource.OpenConnectionAsync(leadership))
        {
            candidates = [.. await connection.QueryAsync<Candidate>(new CommandDefinition(Candidates, cancellationToken: leadership))];
        }

        var current = candidates.ToDictionary(c => c.Id, c => c.RunId);
        foreach (var gone in _ended.Where(e => !current.TryGetValue(e.Key, out var run) || run != e.Value).Select(e => e.Key))
        {
            _ended.TryRemove(gone, out _);
        }

        // ReadAsync claims the session before its first await, so the reader is in _reading when this loop moves on.
        foreach (var candidate in candidates.Where(c => !_ended.TryGetValue(c.Id, out var run) || run != c.RunId))
        {
            _ = ReadInBackgroundAsync(candidate.Id, leadership);
        }
    }

    private async Task ReadInBackgroundAsync(Guid sessionId, CancellationToken leadership)
    {
        try
        {
            await ReadAsync(sessionId, leadership);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Reading the Cursor run of agent session {SessionId} failed", sessionId);
        }
        catch (OperationCanceledException) when (leadership.IsCancellationRequested)
        {
            // The host is stopping or this instance lost the lead.
        }
    }

    // Reads the session's run until it ends or the token is cancelled. Returns at once when this instance already reads the session, or when the session is not
    // a live cursor session with a run.
    public async Task ReadAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_reading.TryAdd(sessionId, done.Task))
        {
            return;
        }

        try
        {
            var session = await LoadAsync(sessionId, cancellationToken);
            var connection = session is null ? null : await connections.GetAsync(session.ConnectionId, cancellationToken);
            if (session is not null && connection?.Cursor is not null)
            {
                await ReadRunAsync(sessionId, session, connection, cancellationToken);
            }
        }
        finally
        {
            _reading.TryRemove(sessionId, out _);
            done.SetResult();
        }
    }

    private async Task<SessionRow?> LoadAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await using var database = await dataSource.OpenConnectionAsync(cancellationToken);
        return await database.QuerySingleOrDefaultAsync<SessionRow>(new CommandDefinition(Load, new { sessionId }, cancellationToken: cancellationToken));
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
        var terminal = runEvent is { Kind: "status", Status: { } ended } && Terminal.Contains(ended);
        if (!terminal)
        {
            await TouchAsync(run, stop);
        }

        var clean = runEvent with { Text = runEvent.Text is null ? null : CursorSessionEnd.SafeText(runEvent.Text, [.. run.Secrets]) };
        if (clean.Kind != "status" || clean.Status == RunningStatus)
        {
            run.Running = true;
        }

        switch (clean.Kind)
        {
            case "response" or "assistant":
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
            // Stop cancels the run and ends its session itself, so it finds the session ended here and nothing changes; a run cancelled inside Cursor ends it now.
            await EndCancelledAsync(run, stop);
        }
        else
        {
            var text = status == "FINISHED" ? run.Response : run.Error;
            text ??= summary is null ? await SummaryAsync(run, stop) : CursorRunMap.Limit(CursorSessionEnd.SafeText(summary, [.. run.Secrets]));
            await WriteTerminalAsync(run, status == "FINISHED" ? CursorRunMap.Finished(run.SessionId, run.RunId, text) : CursorRunMap.Errored(run.SessionId, run.RunId, text), stop);
        }

        // Only now is the run done with: if a write above threw, a later pass reads it again.
        _ended[run.SessionId] = run.RunId;
    }

    private async Task EndCancelledAsync(Watched run, CancellationToken stop)
    {
        IReadOnlyList<Guid> ended;
        await using (var database = await dataSource.OpenConnectionAsync(stop))
        {
            ended = [.. await database.QueryAsync<Guid>(new CommandDefinition(
                EndCancelled, new { sessionId = run.SessionId, runId = run.RunId, now = time.GetUtcNow(), reason = AgentEndReasons.Canceled, detail = CancelledDetail }, cancellationToken: stop))];
        }

        if (ended.Count > 0)
        {
            await notifier.ChangedAsync(run.SessionId, AgentSessionStates.Canceled);
        }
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
        if (await database.ExecuteScalarAsync<bool>(new CommandDefinition(IsLive, new { sessionId = run.SessionId, runId = run.RunId }, cancellationToken: stop)))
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

    // The leader lock: the lease connection, and a token the readers share that is cancelled when the lock is given up or lost.
    private sealed class Leadership : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection;
        private readonly CancellationTokenSource _lead;

        public Leadership(NpgsqlConnection connection, CancellationToken stoppingToken)
        {
            _connection = connection;
            _lead = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        }

        public CancellationToken Token => _lead.Token;

        // False when the lease connection is gone (the server ended it or the network did), so the lock is too.
        public async Task<bool> IsAliveAsync(ILogger logger, CancellationToken stoppingToken)
        {
            try
            {
                await _connection.ExecuteScalarAsync<int>(new CommandDefinition(CheckLeader, cancellationToken: stoppingToken));
                return true;
            }
            catch (Exception lost) when (lost is NpgsqlException or InvalidOperationException)
            {
                logger.LogWarning(lost, "The Cursor run watcher lost its leader lock");
                return false;
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await _lead.CancelAsync();
            }
            finally
            {
                try
                {
                    await _connection.DisposeAsync();
                }
                finally
                {
                    _lead.Dispose();
                }
            }
        }
    }

    private sealed record Candidate(Guid Id, string RunId);

    private sealed record SessionRow(Guid ConnectionId, Guid CreatedBy, string AgentId, string RunId, DateTimeOffset? RunStartedAt);
}
