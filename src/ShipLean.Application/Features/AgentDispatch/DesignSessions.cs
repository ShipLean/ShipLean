using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.AgentDispatch;

// IDesignSessions (C4, C5): a design's own agent session, one live per design. SendAsync starts it with startText as the guidance (the `created`
// webhook says shipleanMode: design) or, when one is live, queues a `prompted` delivery with promptText on that session by its id. EndAsync stops it
// the way Stop does. Nothing here touches the Feature's own session slot: Start agent and Stop work as they did.
public sealed class DesignSessions(NpgsqlDataSource dataSource, AgentSessionStarter starter, AgentPrompter prompter) : IDesignSessions
{
    public async Task<DesignSessionLive?> LiveAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<DesignSessionLive>(new CommandDefinition(
            $"""
            SELECT id AS sessionId, state FROM agent_session
            WHERE work_item_id = @featureId AND mode = 'design' AND design_name = @designName AND state IN {AgentSessionStates.LiveSql} AND stop_requested_at IS NULL
            """,
            new { featureId, designName }, cancellationToken: cancellationToken));
    }

    public async Task<DesignSessionSent> SendAsync(
        Guid featureId, string designName, Guid senderId, string startText, string promptText, CancellationToken cancellationToken)
    {
        // Two tries: a starter that loses the race for the design's slot finds the winner's session live on the second.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (await LiveAsync(featureId, designName, cancellationToken) is { } live)
            {
                if (await prompter.PromptDesignAsync(featureId, live.SessionId, senderId, promptText, cancellationToken) == AgentPromptOutcome.Queued)
                {
                    return new DesignSessionSent(live.SessionId, false);
                }

                continue; // it ended between the read and the queue: start a fresh one
            }

            var outcome = await starter.StartDesignAsync(featureId, designName, senderId, startText, cancellationToken);
            switch (outcome)
            {
                case { SessionId: { } id }:
                    return new DesignSessionSent(id, true);
                case { Block: AgentStartBlock.LiveSession }:
                    continue;
                case { Block: { } block }:
                    throw ApiException.Validation(AgentStartMessages.For(block));
                default:
                    throw ApiException.Internal();
            }
        }

        throw ApiException.Conflict("This design's agent session is changing. Try again.");
    }

    public async Task EndAsync(Guid featureId, string designName, Guid userId, CancellationToken cancellationToken)
    {
        if (await LiveAsync(featureId, designName, cancellationToken) is { } live)
        {
            await prompter.StopDesignAsync(featureId, live.SessionId, userId, cancellationToken);
        }
    }
}
