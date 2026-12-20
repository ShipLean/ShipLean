using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// Queues the follow-ups to a live session: a person's comment (hooked from CommentStore after commit) and Stop. Each becomes a
// `prompted` agent_delivery plus a `prompt` agent_activity row, written in one transaction that holds the session row's lock
// (SELECT ... FOR UPDATE), so the delivery's seq is max + 1 with no gap or duplicate. Stop also sets stop_requested_at; the session
// stays live until the agent answers (C2 turns its `response` into canceled) or AgentDeliverer cancels it after 10 minutes.
// A design session's batch and End go through PromptDesignAsync and StopDesignAsync, by session id; the item paths never see a design session.
// A comment with an agent stamp is never a prompt: that is how an agent's own comments stay out of its own inbox.
public sealed class AgentPrompter(NpgsqlDataSource dataSource, AgentSessionNotifier notifier, TimeProvider time, ILogger<AgentPrompter> logger) : IAgentPrompts
{
    private readonly AgentContextLoader _loader = new(dataSource);

    // Never throws into the comment write that is already committed.
    public async Task CommentAddedAsync(Guid commentId, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            var comment = await connection.QuerySingleOrDefaultAsync<AgentPromptCommentRow>(new CommandDefinition(
                "SELECT work_item_id AS workItemId, author_id AS authorId, agent_name AS agentName, body, created_at AS createdAt FROM comment WHERE id = @commentId AND archived_at IS NULL",
                new { commentId }, cancellationToken: cancellationToken));
            if (comment is not { AgentName: null, AuthorId: { } authorId })
            {
                return;
            }

            var author = await UserAsync(connection, authorId, cancellationToken);
            await QueueAsync(comment.WorkItemId, null, author, comment.Body, commentId.ToString(), null, comment.CreatedAt, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Could not queue a prompted agent delivery for comment {CommentId}", commentId);
        }
    }

    public async Task<AgentPromptOutcome> StopAsync(Guid workItemId, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var author = await UserAsync(connection, userId, cancellationToken);
        return await QueueAsync(workItemId, null, author, string.Empty, null, AgentPromptInput.StopSignal, time.GetUtcNow(), cancellationToken);
    }

    // A design session is addressed by its id: the batch is a `prompted` delivery with the batch text as its body (C5). Item comments never reach it.
    public async Task<AgentPromptOutcome> PromptDesignAsync(Guid workItemId, Guid sessionId, Guid userId, string body, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var author = await UserAsync(connection, userId, cancellationToken);
        return await QueueAsync(workItemId, sessionId, author, body, null, null, time.GetUtcNow(), cancellationToken);
    }

    // Ends a design session the way Stop ends the item's: a `prompted` with signal "stop".
    public async Task<AgentPromptOutcome> StopDesignAsync(Guid workItemId, Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var author = await UserAsync(connection, userId, cancellationToken);
        return await QueueAsync(workItemId, sessionId, author, string.Empty, null, AgentPromptInput.StopSignal, time.GetUtcNow(), cancellationToken);
    }

    private static Task<AgentUserInput> UserAsync(NpgsqlConnection connection, Guid userId, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<AgentUserInput>(new CommandDefinition(
            "SELECT id::text AS id, name, email FROM app_user WHERE id = @userId", new { userId }, cancellationToken: cancellationToken));

    private async Task<AgentPromptOutcome> QueueAsync(
        Guid workItemId, Guid? designSessionId, AgentUserInput author, string body, string? commentId, string? signal, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var session = await connection.QuerySingleOrDefaultAsync<AgentSessionRow>(new CommandDefinition(
            $"""
            SELECT id, connection_id AS connectionId, created_by AS createdBy, created_at AS createdAt, repo_url AS repoUrl, base_branch AS baseBranch
            FROM agent_session
            WHERE work_item_id = @workItemId AND state IN {AgentSessionStates.LiveSql}
              AND (@designSessionId::uuid IS NULL AND mode <> 'design' OR id = @designSessionId AND mode = 'design')
            """,
            new { workItemId, designSessionId }, cancellationToken: cancellationToken));
        if (session is null)
        {
            return AgentPromptOutcome.NoLiveSession;
        }

        var input = await _loader.LoadAsync(
            workItemId, session.Id, session.CreatedAt, session.ConnectionId, session.CreatedBy, new AgentRepositoryInput(session.RepoUrl, session.BaseBranch), null, cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var locked = await connection.QuerySingleOrDefaultAsync<LockedSession>(new CommandDefinition(
            $"SELECT state, last_activity_at AS lastActivityAt, stop_requested_at AS stopRequestedAt FROM agent_session WHERE id = @id AND state IN {AgentSessionStates.LiveSql} FOR UPDATE",
            new { id = session.Id }, transaction, cancellationToken: cancellationToken));
        if (locked is null)
        {
            return AgentPromptOutcome.NoLiveSession;
        }

        if (designSessionId is not null && signal is null && locked.StopRequestedAt is not null)
        {
            return AgentPromptOutcome.NoLiveSession; // a stopping design session is not live: the next Send starts a fresh one
        }

        if (signal is not null)
        {
            if (locked.StopRequestedAt is not null)
            {
                return AgentPromptOutcome.AlreadyStopping;
            }

            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE agent_session SET stop_requested_at = @at WHERE id = @id", new { id = session.Id, at }, transaction, cancellationToken: cancellationToken));
        }

        await WritePromptAsync(connection, transaction, session.Id, input, author, body, commentId, signal, at, locked, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(session.Id);
        return AgentPromptOutcome.Queued;
    }

    // A ritual session has no item, so it is addressed by its id. A reply is taken only while the session waits for an answer and no Stop was pressed.
    public Task<bool> PromptRitualAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken)
        => QueueRitualAsync(sessionId, userId, text, null, cancellationToken);

    // Stop asks the agent to stop and leaves the session live until it answers, as for an item's session. Pressed again while stopping it queues nothing and is still true.
    public Task<bool> StopRitualAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
        => QueueRitualAsync(sessionId, userId, string.Empty, AgentPromptInput.StopSignal, cancellationToken);

    private async Task<bool> QueueRitualAsync(Guid sessionId, Guid userId, string body, string? signal, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var facts = await connection.QuerySingleOrDefaultAsync<RitualPromptRow>(new CommandDefinition(
            """
            SELECT s.id AS sessionId, s.connection_id AS connectionId, s.created_by AS createdBy, s.created_at AS createdAt, s.repo_url AS repoUrl, s.base_branch AS baseBranch,
                   r.id AS ritualId, r.name, r.project_id AS projectId, u.id AS runId, u.scheduled_for AS scheduledFor
            FROM agent_session s JOIN ritual r ON r.id = s.ritual_id JOIN ritual_run u ON u.agent_session_id = s.id
            WHERE s.id = @sessionId AND s.mode = 'ritual'
            """,
            new { sessionId }, cancellationToken: cancellationToken));
        if (facts is null)
        {
            return false;
        }

        var author = await UserAsync(connection, userId, cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var locked = await connection.QuerySingleOrDefaultAsync<LockedSession>(new CommandDefinition(
            $"SELECT state, last_activity_at AS lastActivityAt, stop_requested_at AS stopRequestedAt FROM agent_session WHERE id = @sessionId AND state IN {AgentSessionStates.LiveSql} FOR UPDATE",
            new { sessionId }, transaction, cancellationToken: cancellationToken));
        if (locked is null || signal is null && (locked.State != AgentSessionStates.InputRequired || locked.StopRequestedAt is not null))
        {
            return false;
        }

        if (signal is not null && locked.StopRequestedAt is not null)
        {
            return true; // already stopping: one stop is queued
        }

        var at = time.GetUtcNow();
        if (signal is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE agent_session SET stop_requested_at = @at WHERE id = @sessionId", new { sessionId, at }, transaction, cancellationToken: cancellationToken));
        }

        var input = await AgentContextLoader.LoadRitualAsync(
            connection, transaction,
            new AgentRitualFacts(facts.SessionId, facts.CreatedAt, facts.ConnectionId, facts.CreatedBy, facts.ProjectId, facts.RitualId, facts.Name, facts.RunId, facts.ScheduledFor, facts.RepoUrl, facts.BaseBranch, null),
            cancellationToken);
        await WritePromptAsync(connection, transaction, sessionId, input, author, body, null, signal, at, locked, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(sessionId);
        return true;
    }

    private sealed record RitualPromptRow(
        Guid SessionId, Guid ConnectionId, Guid CreatedBy, DateTimeOffset CreatedAt, string RepoUrl, string BaseBranch, Guid RitualId, string Name, Guid ProjectId, Guid RunId,
        DateTimeOffset? ScheduledFor);

    // The `prompted` delivery and the `prompt` activity of one prompt, on the transaction that holds the session row's lock.
    private async Task WritePromptAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sessionId, AgentContextInput input, AgentUserInput author, string body, string? commentId, string? signal,
        DateTimeOffset at, LockedSession locked, CancellationToken cancellationToken)
    {
        var activityId = Guid.CreateVersion7();
        var rendered = AgentContextRenderer.RenderPrompted(
            input, new AgentPromptInput(activityId.ToString(), author, at, body, commentId, signal), AgentSessionStates.ToLinearStatus(locked.State), locked.LastActivityAt).ToJsonString();
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO agent_delivery (id, session_id, seq, action, body, next_attempt_at, status, created_at)
            SELECT @id, @sessionId, coalesce(max(seq), 0) + 1, 'prompted', @body::jsonb, @now, 'pending', @now FROM agent_delivery WHERE session_id = @sessionId
            """,
            new { id = Guid.CreateVersion7(), sessionId = sessionId, body = rendered, now = time.GetUtcNow() }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO agent_activity (id, session_id, type, body, signal, created_at) VALUES (@id, @sessionId, 'prompt', @body, @signal, @at)",
            new { id = activityId, sessionId = sessionId, body = signal is null ? body : null, signal, at }, transaction, cancellationToken: cancellationToken));
    }

    private sealed record LockedSession(string State, DateTimeOffset LastActivityAt, DateTimeOffset? StopRequestedAt);
}
