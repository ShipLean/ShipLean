using System.Data.Common;
using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// The lock on an item's state while an automation's agent works, inside the store's transaction. The caller has locked the work
// item row, which orders this against every other move and against a start. Lock order: work item, agent session, run. Only the
// run row is locked here: a session that ends at the same moment holds its session row and then waits for the run, never for
// the item, so neither can wait for the other in a circle.
public sealed class StateLocks(IStateLockReads reads) : IStateLocks
{
    // The open run and, for a move that may claim, the board's settings when they hold a transition: one query for every move.
    private const string OpenRunSql =
        """
        WITH open_run AS (
            SELECT id, transition_id, chain_depth FROM automation_run WHERE work_item_id = @workItemId AND ended_at IS NULL FOR UPDATE
        )
        SELECT (SELECT id FROM open_run) AS runId, (SELECT transition_id FROM open_run) AS transitionId, (SELECT chain_depth FROM open_run) AS chainDepth,
               (SELECT settings::text FROM board
                WHERE project_id = @projectId AND level = @level AND jsonb_array_length(coalesce(settings->'transitions', '[]')) > 0) AS settings
        """;

    public async Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        var connection = transaction.Connection!;
        var mayClaim = move.Source is StateMoveSource.Person or StateMoveSource.Automation && move.ActorId is not null;
        var found = await connection.QuerySingleAsync<OpenRow>(new CommandDefinition(
            OpenRunSql, new { workItemId = move.WorkItemId, projectId = move.ProjectId, level = mayClaim ? TransitionStates.BoardLevel(move.Type) : null },
            transaction, cancellationToken: cancellationToken));
        var own = found.RunId is not null && found.RunId == move.RunId;
        if (found.RunId is not null && !own)
        {
            // Read after the run is locked, in a statement of its own, so it sees what committed while this one waited.
            var held = await reads.HeldAsync([move.WorkItemId], transaction, cancellationToken);
            if (held.TryGetValue(move.WorkItemId, out var holder))
            {
                throw ApiException.StateLocked(holder.Message);
            }
        }

        // An automation's move continues a chain only from its own run.
        var claim = move.Source == StateMoveSource.Person || own
            ? await MatchAsync(move, found.Settings, transaction, cancellationToken)
            : null;
        if (claim is not null && move.Source == StateMoveSource.Automation)
        {
            var verdict = AutomationChain.Check(found.ChainDepth!.Value, found.TransitionId == claim.TransitionId);
            if (verdict != AutomationChain.Verdict.Allowed)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE automation_run SET chain_stopped = @stopped WHERE id = @runId",
                    new { runId = found.RunId, stopped = verdict == AutomationChain.Verdict.Limit ? AutomationTexts.ChainLimit : AutomationTexts.ChainRepeat },
                    transaction, cancellationToken: cancellationToken));
                claim = null;
            }
        }

        if (found.RunId is { } openRun)
        {
            var reason = AutomationEndReason.Overtaken;
            if (own)
            {
                reason = move.Source == StateMoveSource.Webhook ? AutomationEndReason.Closed : AutomationEndReason.Moved;
            }

            await AutomationRunWrites.EndAsync(transaction, openRun, reason, move.At, nextStateId: own ? move.ToStateId : null);
        }

        var claimed = claim is not null && await InsertRunAsync(
            move, claim, own ? found.RunId : null, own ? found.ChainDepth!.Value + 1 : 1, transaction, cancellationToken);
        return claimed || own ? [new StateLockChanged(move.ProjectId, move.WorkItemId, claimed)] : [];
    }

    // Every state of the project, archived ones included.
    public static async Task<IReadOnlyList<TransitionState>> StatesAsync(
        DbConnection connection, Guid projectId, DbTransaction? transaction, CancellationToken cancellationToken)
        => [.. (await connection.QueryAsync<StateRow>(new CommandDefinition(
                "SELECT id, type, name, archived_at IS NOT NULL AS archived, category FROM state WHERE project_id = @projectId ORDER BY sort_order, name",
                new { projectId }, transaction, cancellationToken: cancellationToken)))
            .Select(s => new TransitionState(s.Id, Enum.Parse<WorkItemTypeId>(s.Type, ignoreCase: true), s.Name, s.Archived, Enum.Parse<StateCategory>(s.Category, ignoreCase: true)))];

    private static async Task<Claim?> MatchAsync(StateMove move, string? settings, DbTransaction transaction, CancellationToken cancellationToken)
    {
        if (settings is null)
        {
            return null;
        }

        var board = JsonSerializer.Deserialize<BoardSettingsJson>(settings, PersistedJson.Options)!;
        var states = await StatesAsync(transaction.Connection!, move.ProjectId, transaction, cancellationToken);
        var transition = TransitionStates.Match(board.Transitions, states, move.Type, move.FromStateId, move.ToStateId);
        if (transition is null)
        {
            return null;
        }

        var action = transition.Actions.First(a => a.Kind == "agent");
        return new Claim(transition.Id, action.Prompt, action.ConnectionId);
    }

    // True when the run holds the item. A live session on the item, a stopped one that has not confirmed included, means no
    // agent can start: the run is written already ended, so the item's page can say why.
    private static async Task<bool> InsertRunAsync(
        StateMove move, Claim claim, Guid? parentRunId, int depth, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var live = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            $"SELECT EXISTS (SELECT 1 FROM agent_session WHERE work_item_id = @workItemId AND mode <> 'design' AND state IN {AgentSessionStates.LiveSql})",
            new { workItemId = move.WorkItemId }, transaction, cancellationToken: cancellationToken));
        var at = move.At.ToUniversalTime();
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO automation_run (id, project_id, work_item_id, transition_id, from_state_id, to_state_id, connection_id, prompt, started_by,
                                        parent_run_id, chain_depth, status, phase, claimed_at, lock_until, ended_at, end_reason, block)
            VALUES (@id, @projectId, @workItemId, @transitionId, @from, @to,
                    coalesce(@connectionId, (SELECT agent_connection_id FROM project WHERE id = @projectId)), @prompt, @startedBy,
                    @parentRunId, @depth, @status, 'starting', @at, @lockUntil, @endedAt, @endReason, @block)
            """,
            new
            {
                id = Guid.CreateVersion7(),
                projectId = move.ProjectId,
                workItemId = move.WorkItemId,
                transitionId = claim.TransitionId,
                from = move.FromStateId,
                to = move.ToStateId,
                connectionId = claim.ConnectionId,
                prompt = claim.Prompt,
                startedBy = move.ActorId,
                parentRunId,
                depth,
                status = live ? "ended" : "claimed",
                at,
                lockUntil = at.AddHours(24),
                endedAt = live ? at : (DateTimeOffset?)null,
                endReason = live ? JsonNamingPolicy.CamelCase.ConvertName(nameof(AutomationEndReason.NotStarted)) : null,
                block = live ? JsonNamingPolicy.CamelCase.ConvertName(nameof(AgentStartBlock.LiveSession)) : null,
            },
            transaction, cancellationToken: cancellationToken));
        return !live;
    }

    private sealed record OpenRow(Guid? RunId, string? TransitionId, int? ChainDepth, string? Settings);

    private sealed record Claim(string TransitionId, string Prompt, Guid? ConnectionId);

    private sealed record StateRow(Guid Id, string Type, string Name, bool Archived, string Category);
}
