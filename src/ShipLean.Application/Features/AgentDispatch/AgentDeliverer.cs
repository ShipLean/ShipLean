using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// Sends the agent_delivery outbox through the transport of the session's connection type (Transports/): the signed webhook of a linear-compatible
// connection is LinearWebhookTransport. A transport answers Sent, Failed or Capacity; Capacity is never retried: the session ends failed with the end reason capacity.
// A pass (RunDueAsync) claims the due row of one session at a time with FOR UPDATE SKIP LOCKED and a lease (claimed_until), only
// ever a session's lowest pending row, so a session's rows go out strictly in seq order and two instances never send the same row.
// A failure (for a webhook: another status than 200, a redirect, a timeout, no connection) follows AgentDeliverySchedule.
// Only a `created` that runs out of retries fails its session; a `prompted` that does is marked failed and logged, and the session carries on.
// A send is at least once: a row whose "sent" mark could not be written is sent again, so receivers dedupe on Linear-Delivery (the relay does).
// Every send (a try that counts towards attempts) is recorded in agent_delivery_attempt with its status, scrubbed error, duration
// and next try time. The error is scrubbed (AgentErrorText.Scrub) once, where it is built, so the attempt row, last_error, the
// warning logs and the end detail all get the same safe value.
// The hosted loop is AgentDeliveryService; tests drive a pass directly with their own clock.
public sealed class AgentDeliverer
{
    public const string HttpClientName = "agent-delivery";
    public const string EventHeaderValue = "AgentSessionEvent";

    // A row's lease: longer than the 5 s request, so a sender that died frees the row soon.
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    // The agent has this long after Stop to answer before the session is canceled.
    private static readonly TimeSpan StopGrace = TimeSpan.FromMinutes(10);

    private readonly NpgsqlDataSource dataSource;
    private readonly IAgentConnections connections;
    private readonly AgentTransports transports;
    private readonly AgentSessionNotifier notifier;
    private readonly IAgentDeliveryAttempts deliveryAttempts;
    private readonly TimeProvider time;
    private readonly ILogger<AgentDeliverer> logger;

    // The webhook only: what a host that sends nothing but linear-compatible deliveries needs (and what the delivery tests build).
    public AgentDeliverer(
        NpgsqlDataSource dataSource, IAgentConnections connections, IHttpClientFactory httpClients, AgentSessionNotifier notifier,
        IAgentDeliveryAttempts deliveryAttempts, TimeProvider time, ILogger<AgentDeliverer> logger)
        : this(dataSource, connections, new AgentTransports([new LinearWebhookTransport(httpClients, time)]), notifier, deliveryAttempts, time, logger)
    {
    }

    internal AgentDeliverer(
        NpgsqlDataSource dataSource, IAgentConnections connections, AgentTransports transports, AgentSessionNotifier notifier,
        IAgentDeliveryAttempts deliveryAttempts, TimeProvider time, ILogger<AgentDeliverer> logger)
    {
        this.dataSource = dataSource;
        this.connections = connections;
        this.transports = transports;
        this.notifier = notifier;
        this.deliveryAttempts = deliveryAttempts;
        this.time = time;
        this.logger = logger;
    }

    // Sends every row that is due now. Returns how many it tried.
    public async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var tried = 0;
        while (await ClaimAsync(cancellationToken) is { } row)
        {
            await DeliverAsync(row, cancellationToken);
            tried++;
        }

        return tried;
    }

    // A session that was told to stop and has not ended by itself after StopGrace is canceled; its unsent deliveries are dropped.
    // One idempotent UPDATE, safe on every instance.
    public async Task<int> CancelUnansweredStopsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var canceled = (await connection.QueryAsync<Guid>(new CommandDefinition(
            $"""
            WITH ended AS (
                UPDATE agent_session SET state = 'canceled', ended_at = @now, end_reason = @reason, end_detail = NULL
                WHERE state IN {AgentSessionStates.LiveSql} AND stop_requested_at <= @cutoff
                RETURNING id),
            dropped AS (
                UPDATE agent_delivery d SET status = 'failed', claimed_until = NULL, last_error = 'The session was canceled.'
                FROM ended WHERE d.session_id = ended.id AND d.status = 'pending')
            SELECT id FROM ended
            """,
            new { now, cutoff = now - StopGrace, reason = AgentEndReasons.Canceled }, cancellationToken: cancellationToken))).ToList();
        foreach (var id in canceled)
        {
            logger.LogInformation("Agent session {SessionId} was canceled: the agent did not answer Stop in time", id);
            await notifier.ChangedAsync(id, AgentSessionStates.Canceled);
        }

        return canceled.Count;
    }

    private async Task<AgentDeliveryRow?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AgentDeliveryRow>(new CommandDefinition(
            """
            WITH due AS (
                SELECT d.id FROM agent_delivery d
                WHERE d.status = 'pending' AND d.next_attempt_at <= @now AND (d.claimed_until IS NULL OR d.claimed_until <= @now)
                  AND d.seq = (SELECT min(x.seq) FROM agent_delivery x WHERE x.session_id = d.session_id AND x.status = 'pending')
                ORDER BY d.next_attempt_at, d.seq
                LIMIT 1
                FOR UPDATE SKIP LOCKED),
            claimed AS (
                UPDATE agent_delivery d SET claimed_until = @until FROM due WHERE d.id = due.id
                RETURNING d.id, d.session_id, d.seq, d.action, d.body::text AS body, d.attempts)
            SELECT c.id, c.session_id AS sessionId, c.seq, c.action, c.body, c.attempts, s.connection_id AS connectionId, s.state AS sessionState
            FROM claimed c JOIN agent_session s ON s.id = c.session_id
            """,
            new { now, until = now + Lease }, cancellationToken: cancellationToken));
    }

    private async Task DeliverAsync(AgentDeliveryRow row, CancellationToken cancellationToken)
    {
        if (row.Action == "prompted" && AgentSessionStates.IsTerminal(row.SessionState))
        {
            await DropAsync(row, cancellationToken);
            return;
        }

        AgentConnection? agent = null;
        int? status = null;
        string? raw;
        string? capacity = null;
        var at = time.GetUtcNow();
        var started = time.GetTimestamp();
        try
        {
            agent = await connections.GetAsync(row.ConnectionId, cancellationToken);
            if (agent is null)
            {
                raw = "The agent connection no longer exists.";
            }
            else
            {
                var sent = await transports.For(agent.Type).SendAsync(row, agent, cancellationToken);
                switch (sent)
                {
                    case AgentSendResult.Sent ok:
                        (status, raw) = (ok.Status, null);
                        break;
                    case AgentSendResult.Failed failed:
                        (status, raw) = (failed.Status, failed.Error);
                        break;
                    case AgentSendResult.Capacity full:
                        (status, raw, capacity) = (null, full.Reason, full.Reason);
                        break;
                    default:
                        throw new InvalidOperationException("Unknown agent send result.");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            raw = "No answer within 5 seconds.";
        }
        catch (Exception failed)
        {
            raw = $"{failed.GetType().Name}: {failed.Message}";
        }

        var durationMs = (int)Math.Min(int.MaxValue, time.GetElapsedTime(started).TotalMilliseconds);
        var error = AgentErrorText.Scrub(raw);
        var attempt = row.Attempts + 1;
        // One reading of the clock for this failure: the attempt row's next_attempt_at and the delivery row's are the same instant.
        var now = time.GetUtcNow();
        var nextAttemptAt = error is not null && capacity is null && AgentDeliverySchedule.RetryAfter(row.Action, attempt) is { } wait ? now + wait : (DateTimeOffset?)null;
        await deliveryAttempts.RecordAsync(new AgentDeliveryAttemptCreate(row.Id, row.ConnectionId, attempt, at, status, error, durationMs, nextAttemptAt), cancellationToken);

        if (error is null)
        {
            await MarkSentAsync(row, cancellationToken);
            return;
        }

        await FailedAsync(row, agent?.Name ?? row.ConnectionId.ToString(), error, now, capacity is not null, cancellationToken);
    }

    // The receiver has the delivery already, so a failed write is tried once more before it is left pending: left pending, the row is
    // sent again, which is why receivers must dedupe on the Linear-Delivery header (the relay does).
    private async Task MarkSentAsync(AgentDeliveryRow row, CancellationToken cancellationToken)
    {
        try
        {
            await WriteSentAsync(row, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogWarning(failed, "Could not record agent delivery {DeliveryId} as sent; trying once more", row.Id);
            await WriteSentAsync(row, cancellationToken);
        }
    }

    private async Task WriteSentAsync(AgentDeliveryRow row, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_delivery SET status = 'sent', attempts = attempts + 1, claimed_until = NULL, last_error = NULL WHERE id = @id AND status = 'pending'",
            new { id = row.Id }, cancellationToken: cancellationToken));
    }

    private async Task DropAsync(AgentDeliveryRow row, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_delivery SET status = 'failed', claimed_until = NULL, last_error = 'The session had already ended.' WHERE id = @id AND status = 'pending'",
            new { id = row.Id }, cancellationToken: cancellationToken));
    }

    private async Task FailedAsync(AgentDeliveryRow row, string connectionName, string error, DateTimeOffset now, bool capacity, CancellationToken cancellationToken)
    {
        var attempts = row.Attempts + 1;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (!capacity && AgentDeliverySchedule.RetryAfter(row.Action, attempts) is { } wait)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE agent_delivery SET attempts = @attempts, next_attempt_at = @next, claimed_until = NULL, last_error = @error WHERE id = @id AND status = 'pending'",
                new { id = row.Id, attempts, next = now + wait, error }, cancellationToken: cancellationToken));
            logger.LogWarning(
                "Agent delivery {DeliveryId} ({Action}, try {Attempt}) to connection {Connection} ({ConnectionId}) failed: {Error} Trying again in {Wait}.",
                row.Id, row.Action, attempts, connectionName, row.ConnectionId, error, wait);
            return;
        }

        if (row.Action != "created")
        {
            // A follow-up the receiver never took is lost, but the session it was for is still running: only a `created` that
            // never arrives fails the session, because then no agent ever heard of it.
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE agent_delivery SET status = 'failed', attempts = @attempts, claimed_until = NULL, last_error = @error WHERE id = @id AND status = 'pending'",
                new { id = row.Id, attempts, error }, cancellationToken: cancellationToken));
            logger.LogWarning(
                "Agent delivery {DeliveryId} ({Action}, try {Attempt}) to connection {Connection} ({ConnectionId}) failed for good: {Error} Session {SessionId} is left running.",
                row.Id, row.Action, attempts, connectionName, row.ConnectionId, error, row.SessionId);
            await notifier.ChangedAsync(row.SessionId);
            return;
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_delivery SET status = 'failed', attempts = @attempts, claimed_until = NULL, last_error = @error WHERE id = @id AND status = 'pending'",
            new { id = row.Id, attempts, error }, transaction, cancellationToken: cancellationToken));
        var failedSessions = await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE agent_session SET state = 'failed', ended_at = @now, end_reason = @reason, end_detail = @detail WHERE id = @sessionId AND state IN {AgentSessionStates.LiveSql}",
            new { sessionId = row.SessionId, now, reason = capacity ? AgentEndReasons.Capacity : AgentEndReasons.DeliveryFailed, detail = capacity ? error : AgentEndDetail.DeliveryFailed(error, attempts) }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_delivery SET status = 'failed', claimed_until = NULL, last_error = 'The session failed.' WHERE session_id = @sessionId AND status = 'pending'",
            new { sessionId = row.SessionId }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        logger.LogWarning(
            "Agent delivery {DeliveryId} ({Action}, try {Attempt}) to connection {Connection} ({ConnectionId}) failed for good: {Error} Session {SessionId} failed.",
            row.Id, row.Action, attempts, connectionName, row.ConnectionId, error, row.SessionId);
        await notifier.ChangedAsync(row.SessionId, failedSessions > 0 ? AgentSessionStates.Failed : null);
    }
}
