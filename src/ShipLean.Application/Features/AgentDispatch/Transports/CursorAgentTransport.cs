using System.Text.Json.Nodes;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// The cursor-cloud connection's transport: deliveries become Cursor Cloud Agents calls, made as the session's creator (ICursorIdentity).
//   created  -> POST /v1/agents with the id bc-<session>; a 409 counts as sent. The session gets the agent's id, its run id and its Cursor URL.
//   prompted -> a comment is a run (steer while one is active, after unarchiving the agent); Stop cancels the run and ends the session canceled.
//   ended    -> the run is cancelled when Cursor does not report it over (D28), then the agent is archived even if an earlier step failed; safe to repeat.
// A 401 forgets the person's sub-token and tries once more; a plain transient refusal gets one more try. Capacity is never retried: it comes back
// as AgentSendResult.Capacity and the deliverer decides (D7, D12). Nothing here puts a key or token in an error: texts go through CursorSessionEnd.SafeText.
public sealed class CursorAgentTransport(
    ICursorAgentsApi api, ICursorIdentity identity, IAgentSessionTokens sessionTokens, IAgentRelayLaunch relay, NpgsqlDataSource dataSource,
    AgentSessionNotifier notifier, IAgentConnections connections, TimeProvider time) : IAgentTransport
{
    private const string CursorLabel = "Cursor";
    private const string StaleReason = "The session went stale; start a new one.";
    private const string NoRoom = "Cursor has no room for another agent.";

    public string Type => AgentConnectionTypes.CursorCloud;

    public async Task<AgentSendResult> SendAsync(AgentDeliveryRow row, AgentConnection connection, CancellationToken cancellationToken)
    {
        var settings = connection.Cursor ?? throw new InvalidOperationException($"{connection} is not a cursor-cloud connection.");
        try
        {
            var session = await LoadSessionAsync(row.SessionId, cancellationToken);
            return row.Action == "created"
                ? await CreateAsync(row, connection, settings, session, cancellationToken)
                : await FollowUpAsync(row, connection, session, cancellationToken);
        }
        catch (CursorIdentityException refused)
        {
            return new AgentSendResult.Failed(null, CursorSessionEnd.SafeText(refused.Message, connection.ApiKey));
        }
        catch (CursorApiException refused) when (refused.Kind == CursorRefusalKind.Capacity)
        {
            var reason = CursorSessionEnd.SafeText(refused.Body, connection.ApiKey);
            return new AgentSendResult.Capacity(string.IsNullOrWhiteSpace(reason) ? NoRoom : reason);
        }
        catch (CursorApiException refused)
        {
            var detail = CursorSessionEnd.SafeText(refused.Body, connection.ApiKey);
            return new AgentSendResult.Failed(refused.Status, refused.Status is null ? "Cursor could not be reached." : $"Cursor answered {refused.Status}. {detail}".TrimEnd());
        }
    }

    public async Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken)
    {
        if (session.ExternalAgentId is null || await connections.GetAsync(session.ConnectionId, cancellationToken) is not { Cursor: not null } connection)
        {
            return;
        }

        var row = await LoadSessionAsync(session.SessionId, cancellationToken);
        (string Step, CursorApiException Failure)? first = null;

        // D28: an agent ShipLean has given up on must not keep running, so a run Cursor does not report over is cancelled before the archive.
        // A run check Cursor cannot answer is not a terminal report: the run counts as live and is cancelled. Whatever fails, the archive still goes out
        // and the first failure is thrown after it (the hook is claimed once, so nothing would retry it).
        if (session.ExternalRunId is { } runId)
        {
            var live = false;
            try
            {
                live = !await IsTerminalAsync(connection, row, session.ExternalAgentId, runId, cancellationToken);
            }
            catch (CursorApiException refused)
            {
                first = ("check the run", refused);
                live = true;
            }

            if (live)
            {
                try
                {
                    await CallAsync(connection, row.CreatedBy, async call =>
                    {
                        await CursorSessionEnd.CancelRunAsync(api, call, session.ExternalAgentId, runId, cancellationToken);
                        return 0;
                    }, cancellationToken);
                }
                catch (CursorApiException refused)
                {
                    first ??= ("cancel the run", refused);
                }
            }
        }

        try
        {
            await CallAsync(connection, row.CreatedBy, async call =>
            {
                await CursorSessionEnd.ArchiveAsync(api, call, session.ExternalAgentId, cancellationToken);
                return 0;
            }, cancellationToken);
        }
        catch (CursorApiException refused)
        {
            first ??= ("archive the agent", refused);
        }

        if (first is var (step, failure))
        {
            // The end hook's failure is logged unscrubbed by its caller, so nothing of Cursor's raw answer leaves here.
            throw new InvalidOperationException($"Cursor could not {step} for agent {session.ExternalAgentId}: {failure.Status}. {CursorSessionEnd.SafeText(failure.Body, connection.ApiKey)}".TrimEnd());
        }
    }

    private async Task<AgentSendResult> CreateAsync(AgentDeliveryRow row, AgentConnection connection, CursorConnectionSettings settings, SessionRow session, CancellationToken ct)
    {
        var prompt = JsonNode.Parse(row.Body)?["promptContext"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return new AgentSendResult.Failed(null, "The delivery has no prompt context.");
        }

        if (string.IsNullOrWhiteSpace(session.RepoUrl))
        {
            return new AgentSendResult.Failed(null, "The session has no repository to run on.");
        }

        var mcpUrl = await McpUrlAsync(settings, ct);
        if (mcpUrl is null)
        {
            return new AgentSendResult.Failed(null, "No address is set for the agent to reach ShipLean on: set the connection's agent origin or the instance base URL.");
        }

        // The plaintext token exists only here: it goes to Cursor and is never stored, not even in the delivery body.
        var token = await sessionTokens.IssueAsync(row.SessionId, ct);
        var mcp = relay.For(mcpUrl, token, !string.IsNullOrWhiteSpace(settings.Pool));
        var create = CursorCreateBody.Build(row.SessionId, prompt, settings, session.RepoUrl, session.BaseBranch, mcp);
        try
        {
            var created = await CallAsync(connection, session.CreatedBy, call => api.CreateAgentAsync(call, create, ct), ct);
            await RecordAgentAsync(row.SessionId, created.AgentId, created.RunId, created.Url, ct);
        }
        catch (CursorApiException duplicate) when (duplicate.Kind == CursorRefusalKind.Duplicate)
        {
            // The agent exists already: an earlier send reached Cursor and its answer was lost. The run id of that first run is unknown here.
            await RecordAgentAsync(row.SessionId, create.AgentId, null, null, ct);
        }

        return new AgentSendResult.Sent(null);
    }

    private async Task<AgentSendResult> FollowUpAsync(AgentDeliveryRow row, AgentConnection connection, SessionRow session, CancellationToken ct)
    {
        if (session.ExternalAgentId is not { } agentId)
        {
            return new AgentSendResult.Failed(null, "The agent was not created yet.");
        }

        var activity = JsonNode.Parse(row.Body)?["agentActivity"];
        if (activity?["signal"]?.GetValue<string>() == Rendering.AgentPromptInput.StopSignal)
        {
            return await StopAsync(row, connection, session, agentId, ct);
        }

        var text = activity?["content"]?["body"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new AgentSendResult.Failed(null, "The follow-up has no text.");
        }

        if (session.State == AgentSessionStates.Stale)
        {
            // D16: a stale session's token is refused and nothing would revive it, so a run started now would be lost.
            return new AgentSendResult.Failed(null, StaleReason);
        }

        var running = session.ExternalRunId is { } runId && await IsRunningAsync(connection, session, agentId, runId, ct);
        if (!running)
        {
            // The agent was archived when its session ended: a comment after the end wakes it up.
            await CallAsync(connection, session.CreatedBy, async call =>
            {
                await CursorSessionEnd.UnarchiveAsync(api, call, agentId, ct);
                return 0;
            }, ct);
        }

        var run = await CallAsync(connection, session.CreatedBy, call => api.CreateRunAsync(call, agentId, new CursorRunCreate(text, running), ct), ct);
        if (!running)
        {
            await RecordRunAsync(row.SessionId, run.RunId, ct);
        }

        return new AgentSendResult.Sent(null);
    }

    // A run Cursor no longer knows (404) has nothing left to cancel. Any other failure is thrown: the caller treats the run as live.
    private async Task<bool> IsTerminalAsync(AgentConnection connection, SessionRow session, string agentId, string runId, CancellationToken ct)
    {
        try
        {
            return (await CallAsync(connection, session.CreatedBy, call => api.GetRunAsync(call, agentId, runId, ct), ct)).Status is "FINISHED" or "ERROR" or "CANCELLED";
        }
        catch (CursorApiException gone) when (gone.Status == 404)
        {
            return true;
        }
    }

    // A run Cursor no longer knows (404) is not running.
    private async Task<bool> IsRunningAsync(AgentConnection connection, SessionRow session, string agentId, string runId, CancellationToken ct)
    {
        try
        {
            return (await CallAsync(connection, session.CreatedBy, call => api.GetRunAsync(call, agentId, runId, ct), ct)).Status == "RUNNING";
        }
        catch (CursorApiException gone) when (gone.Status == 404)
        {
            return false;
        }
    }

    // Stop: cancel the run, then end the session canceled; the end hook archives the agent.
    private async Task<AgentSendResult> StopAsync(AgentDeliveryRow row, AgentConnection connection, SessionRow session, string agentId, CancellationToken ct)
    {
        if (session.ExternalRunId is { } runId)
        {
            await CallAsync(connection, session.CreatedBy, async call =>
            {
                await CursorSessionEnd.CancelRunAsync(api, call, agentId, runId, ct);
                return 0;
            }, ct);
        }

        await using var database = await dataSource.OpenConnectionAsync(ct);
        var endedIds = await database.QueryAsync<Guid>(new CommandDefinition(
            $"""
            WITH ended AS (
                UPDATE agent_session SET state = 'canceled', ended_at = @now, end_reason = @reason, end_detail = NULL
                WHERE id = @sessionId AND state IN {AgentSessionStates.LiveSql}
                RETURNING id),
            dropped AS (
                UPDATE agent_delivery d SET status = 'failed', claimed_until = NULL, last_error = 'The session was canceled.'
                FROM ended WHERE d.session_id = ended.id AND d.status = 'pending' AND d.id <> @deliveryId)
            SELECT id FROM ended
            """,
            new { sessionId = row.SessionId, deliveryId = row.Id, now = time.GetUtcNow(), reason = AgentEndReasons.Canceled }, cancellationToken: ct));
        // Only a session this Stop ended is counted: a stale or already completed one keeps its state and its finish.
        await notifier.ChangedAsync(row.SessionId, endedIds.Any() ? AgentSessionStates.Canceled : null);
        return new AgentSendResult.Sent(null);
    }

    // One call as the session's creator. A 401 forgets the person's sub-token and tries once more with a new one; a transient refusal gets one more try.
    private async Task<T> CallAsync<T>(AgentConnection connection, Guid creatorId, Func<CursorCall, Task<T>> operation, CancellationToken ct)
    {
        var origin = connection.Cursor!.ApiOrigin;
        var bearer = await identity.BearerForAsync(connection, creatorId, ct);
        var bearers = new List<string?> { connection.ApiKey, bearer };
        var authRetried = false;
        var transientRetried = false;
        try
        {
            return await RunAsync();
        }
        catch (CursorApiException refused)
        {
            // Leaves here for good: the key and every bearer used are taken out of Cursor's words before anything above sees them.
            throw new CursorApiException(refused.Status, CursorSessionEnd.SafeText(refused.Body, [.. bearers]), refused.Kind);
        }

        async Task<T> RunAsync()
        {
            while (true)
            {
                try
                {
                    return await operation(new CursorCall(origin, bearer));
                }
                catch (CursorApiException refused) when (refused.Status == 401 && !authRetried)
                {
                    authRetried = true;
                    await identity.InvalidateAsync(connection.Id, creatorId);
                    bearer = await identity.BearerForAsync(connection, creatorId, ct);
                    bearers.Add(bearer);
                }
                catch (CursorApiException refused) when (refused.Kind == CursorRefusalKind.Transient && !transientRetried)
                {
                    transientRetried = true;
                }
            }
        }
    }

    private async Task<Uri?> McpUrlAsync(CursorConnectionSettings settings, CancellationToken ct)
    {
        var origin = settings.AgentOrigin;
        if (string.IsNullOrWhiteSpace(origin))
        {
            await using var database = await dataSource.OpenConnectionAsync(ct);
            origin = await database.ExecuteScalarAsync<string?>(new CommandDefinition("SELECT base_url FROM instance_settings WHERE btrim(base_url) <> ''", cancellationToken: ct));
        }

        return Uri.TryCreate(AgentUrls.Resource(origin, string.Empty), UriKind.Absolute, out var url) ? url : null;
    }

    private async Task<SessionRow> LoadSessionAsync(Guid sessionId, CancellationToken ct)
    {
        await using var database = await dataSource.OpenConnectionAsync(ct);
        return await database.QuerySingleAsync<SessionRow>(new CommandDefinition(
            """
            SELECT created_by AS CreatedBy, repo_url AS RepoUrl, base_branch AS BaseBranch, external_agent_id AS ExternalAgentId, external_run_id AS ExternalRunId, state AS State
            FROM agent_session WHERE id = @sessionId
            """,
            new { sessionId }, cancellationToken: ct));
    }

    private async Task RecordAgentAsync(Guid sessionId, string agentId, string? runId, string? url, CancellationToken ct)
    {
        await using var database = await dataSource.OpenConnectionAsync(ct);
        await database.ExecuteAsync(new CommandDefinition(
            """
            UPDATE agent_session
            SET external_agent_id = @agentId,
                external_run_id = COALESCE(@runId, external_run_id),
                run_started_at = CASE WHEN @runId IS NULL THEN run_started_at ELSE @now END,
                external_urls = CASE
                    WHEN @url IS NULL OR external_urls @> jsonb_build_array(jsonb_build_object('url', @url)) THEN external_urls
                    ELSE external_urls || jsonb_build_array(jsonb_build_object('label', @label, 'url', @url)) END
            WHERE id = @sessionId
            """,
            new { sessionId, agentId, runId, url, label = CursorLabel, now = time.GetUtcNow() }, cancellationToken: ct));
        // The Cursor link is a change to the session: an open Agent panel refetches through the notifier's AgentSessionChanged event (no state change, so no endedState).
        await notifier.ChangedAsync(sessionId);
    }

    private async Task RecordRunAsync(Guid sessionId, string runId, CancellationToken ct)
    {
        await using var database = await dataSource.OpenConnectionAsync(ct);
        await database.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_session SET external_run_id = @runId, run_started_at = @now WHERE id = @sessionId",
            new { sessionId, runId, now = time.GetUtcNow() }, cancellationToken: ct));
    }

    private sealed record SessionRow(Guid CreatedBy, string? RepoUrl, string? BaseBranch, string? ExternalAgentId, string? ExternalRunId, string State);
}
