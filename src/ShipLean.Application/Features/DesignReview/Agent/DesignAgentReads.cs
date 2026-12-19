using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview.Agent;

// The Agent section of the review page (C1, C5). Null when the project has no agent connection, an archived one counting as none (D16). Otherwise it first settles
// the design's stale batches (their session is gone) so a batch never reads as working past its session, then reads the session, the next batch and the batches.
public sealed class DesignAgentReads(NpgsqlDataSource dataSource, IDesignSessions sessions, TimeProvider clock, IViewerZone viewerZone) : IDesignAgentReads
{
    private const string ConnectionSql =
        "SELECT (p.agent_connection_id IS NOT NULL AND c.archived_at IS NULL) FROM project p LEFT JOIN agent_connection c ON c.id = p.agent_connection_id WHERE p.id = @projectId";

    public async Task<DesignAgentDto?> AgentAsync(Guid projectId, Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (!await connection.QuerySingleOrDefaultAsync<bool>(new CommandDefinition(ConnectionSql, new { projectId }, cancellationToken: cancellationToken)))
        {
            return null;
        }

        var now = clock.GetUtcNow();
        await DesignBatchSettling.SettleAsync(connection, null, sessions, featureId, designName, now, cancellationToken);
        var live = await sessions.LiveAsync(featureId, designName, cancellationToken);
        var batches = await DesignBatchRows.ReadAsync(connection, null, featureId, designName, now, viewerZone.Zone, cancellationToken);
        var (next, older) = await DesignBatchItemReader.OfferedAsync(connection, featureId, designName, live is null, cancellationToken);
        var latest = batches.Count == 0 ? null : batches[^1];
        var ended = latest is not null && await DesignBatchSettling.EndedAsync(connection, latest.Id, cancellationToken);
        var (state, detail) = StateOf(live, latest, ended);
        return new DesignAgentDto(state, detail, next, older, batches);
    }

    private static (DesignSessionState State, string? Detail) StateOf(DesignSessionLive? live, DesignBatchDto? latest, bool ended)
    {
        if (!ended && latest is { State: DesignBatchState.Refused or DesignBatchState.Failed } && (latest.State == DesignBatchState.Refused || live is null))
        {
            return (latest.State == DesignBatchState.Refused ? DesignSessionState.Refused : DesignSessionState.Failed, latest.Detail);
        }

        // A batch from before End (failed by it, or a refusal it left behind) is not the session's state: C1 reads None for "no session yet or it was ended".
        if (live is null)
        {
            return (DesignSessionState.None, null);
        }

        return latest is { State: DesignBatchState.Sending or DesignBatchState.Working } ? (DesignSessionState.Working, null) : (DesignSessionState.Waiting, null);
    }
}
