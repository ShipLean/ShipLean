using System.Data.Common;
using Dapper;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// IRitualSessions (C6): a ritual's own agent session (mode ritual, no work item), one live per ritual. StartAsync inserts the session and its
// `created` delivery on the caller's transaction and opens no connection of its own; it gets no run-log link, and the caller publishes after its
// commit. ux_agent_session_live_ritual decides a second start: the insert does nothing, so the caller's transaction stays usable. Reply and Stop
// are the Prompter's, by session id, and notify after they commit.
public sealed class RitualSessions(AgentPrompter prompter, TimeProvider time) : IRitualSessions
{
    public async Task<Guid?> StartAsync(DbTransaction transaction, RitualSessionStart start, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var sessionId = Guid.CreateVersion7();
        var now = time.GetUtcNow();
        var inserted = await connection.ExecuteAsync(new CommandDefinition(
            $"""
            INSERT INTO agent_session (id, work_item_id, ritual_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode)
            VALUES (@sessionId, NULL, @ritualId, @connectionId, 'submitted', @repoUrl, @baseBranch, @now, @actsAs, @now, 'ritual')
            ON CONFLICT (ritual_id) WHERE state IN {AgentSessionStates.LiveSql} AND mode = 'ritual' DO NOTHING
            """,
            new { sessionId, ritualId = start.RitualId, connectionId = start.ConnectionId, repoUrl = start.RepoUrl, baseBranch = start.BaseBranch, now, actsAs = start.ActsAs },
            transaction, cancellationToken: cancellationToken));
        if (inserted == 0)
        {
            return null;
        }

        var input = await AgentContextLoader.LoadRitualAsync(
            connection, transaction,
            new AgentRitualFacts(
                sessionId, now, start.ConnectionId, start.ActsAs, start.ProjectId, start.RitualId, start.Name, start.RunId, start.ScheduledFor, start.RepoUrl, start.BaseBranch, start.Prompt),
            cancellationToken);
        await AgentSessionStarter.InsertDeliveryAsync(connection, transaction, sessionId, AgentContextRenderer.RenderCreated(input).ToJsonString(), now, cancellationToken);
        return sessionId;
    }

    public Task<bool> ReplyAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken)
        => prompter.PromptRitualAsync(sessionId, userId, text, cancellationToken);

    public Task<bool> StopAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
        => prompter.StopRitualAsync(sessionId, userId, cancellationToken);
}
