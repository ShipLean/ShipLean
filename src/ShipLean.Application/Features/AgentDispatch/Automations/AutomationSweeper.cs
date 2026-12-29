using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// The safety net under the automation runs. A start lost in a restart is started again and given up after five minutes; a run whose
// session ended, went stale or was asked to stop, a settle that stopped half way, and a run past its lock_until are settled. Every
// step is safe to repeat, so several instances may sweep at once.
public sealed class AutomationSweeper(
    NpgsqlDataSource dataSource, IAutomationStarter starter, IAutomationSettler settler, IProjectEvents events, IUsageEvents usage, TimeProvider time,
    ILogger<AutomationSweeper> logger)
{
    private const int BatchSize = 100;

    private static readonly TimeSpan StartAgainAfter = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SettleAgainAfter = TimeSpan.FromMinutes(1);

    // Oldest first, going on from where the last pass stopped and then round to the oldest again, so a hundred runs that fail on every
    // pass cannot keep the ones behind them waiting for good.
    private const string DueSql =
        $"""
        SELECT r.id, r.project_id AS projectId, r.work_item_id AS workItemId, r.status, r.chain_depth AS chainDepth, r.claimed_at AS claimedAt
        FROM automation_run r LEFT JOIN agent_session s ON s.id = r.session_id
        WHERE r.ended_at IS NULL AND (
            r.lock_until <= @now
            OR (r.status = 'claimed' AND r.claimed_at <= @startBefore)
            OR (r.status = 'running' AND NOT coalesce(s.state IN {AgentSessionStates.LiveSql} AND s.stop_requested_at IS NULL, false))
            OR (r.status = 'settling' AND coalesce(r.settling_at, r.claimed_at) <= @settleBefore))
        ORDER BY coalesce((r.claimed_at, r.id) <= (@afterAt::timestamptz, @afterId::uuid), false), r.claimed_at, r.id
        LIMIT @limit
        """;

    private DueRun? _last;

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        List<DueRun> due;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            due = [.. await connection.QueryAsync<DueRun>(new CommandDefinition(
                DueSql,
                new { now, startBefore = now - StartAgainAfter, settleBefore = now - SettleAgainAfter, afterAt = _last?.ClaimedAt, afterId = _last?.Id, limit = BatchSize },
                cancellationToken: cancellationToken))];
        }

        _last = due.LastOrDefault();
        foreach (var run in due)
        {
            try
            {
                await SweepRunAsync(run, now, cancellationToken);
            }
            // A run's own timeout is a cancellation too; only the host stopping ends the pass.
            catch (Exception failed) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(failed, "Could not sweep automation run {RunId}", run.Id);
            }
        }
    }

    private async Task SweepRunAsync(DueRun run, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (run.Status != "claimed")
        {
            await settler.SettleAsync(run.Id, cancellationToken);
        }
        else if (run.ClaimedAt > now - GiveUpAfter)
        {
            await starter.StartAsync(run.Id, cancellationToken);
        }
        else
        {
            await GiveUpAsync(run, now, cancellationToken);
        }
    }

    private async Task GiveUpAsync(DueRun run, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool ended;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            ended = await AutomationRunWrites.EndClaimedAsync(transaction, run.Id, null, now);
            await transaction.CommitAsync(cancellationToken);
        }

        if (!ended)
        {
            // It started or ended while this pass was on its way, which the settler leaves alone, or it keeps a close.
            await settler.SettleAsync(run.Id, cancellationToken);
            return;
        }

        await events.PublishAsync(new StateLockChanged(run.ProjectId, run.WorkItemId, false));
        usage.Track(new UsageEvent(
            UsageEventNames.AutomationFinished, UsageSurface.System, UsageActor.System, run.ProjectId, 1, UsageOutcome.Error, null, null,
            $"system:{nameof(AutomationSweeper)}", now, new Dictionary<string, object>
            {
                [UsageProps.AutomationOutcome] = "notStarted",
                [UsageProps.ChainDepth] = run.ChainDepth,
            }));
    }

    private sealed record DueRun(Guid Id, Guid ProjectId, Guid WorkItemId, string Status, int ChainDepth, DateTimeOffset ClaimedAt);
}
