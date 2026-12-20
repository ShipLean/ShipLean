using System.Data.Common;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Cron;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Scheduling;

// One pass over the rituals that are due (decisions D4 and D9). Every node runs it; the database decides which one gets each ritual:
// the claim takes one due row with FOR UPDATE SKIP LOCKED, so a node that finds the row locked moves to the next one, and the unique
// index on (ritual_id, scheduled_for) is the second wall if two nodes ever did reach the same due time. Due times are compared with
// the database clock (now() of the claiming query, used throughout), never a node's.
//
// Per ritual, in one transaction: claim, work out the due times that have passed, write the run through IRitualRunStarter, move
// next_due_at to the first time after now(), commit, then publish. If the process dies between the commit and PublishAsync, the run
// is written and the time has moved on and only the announcement (the event and the usage record) is lost. That is acceptable: the
// run is the record, and the next read of the ritual shows it; the other order (publish, then commit) could announce a run that was
// rolled back, or start it twice.
public class RitualScheduler(NpgsqlDataSource dataSource, IRitualRunStarter starter, ICronSchedule cron, ILogger<RitualScheduler> logger)
{
    // The most a late start may be late, whatever the interval.
    public static readonly TimeSpan LateLimitCap = TimeSpan.FromHours(6);

    private const string ClaimSql =
        """
        SELECT id, cron, next_due_at, now()
        FROM ritual
        WHERE enabled AND next_due_at <= now() AND id <> ALL(@skip)
        ORDER BY next_due_at
        LIMIT 1
        FOR UPDATE SKIP LOCKED
        """;

    private const string MoveOnSql = "UPDATE ritual SET next_due_at = @nextDueAt WHERE id = @id";

    // Virtual only so a test can replace the pass of the loop that runs it. Repeats until nothing is due. A ritual that fails is rolled back, logged and left out of the rest of this pass, so one broken
    // ritual neither holds up the others nor is tried again in a tight loop.
    public virtual async Task<RitualTickResult> TickAsync(CancellationToken cancellationToken)
    {
        var skip = new List<Guid>();
        var claimed = 0;
        while (true)
        {
            var round = await RoundAsync([.. skip], cancellationToken);
            if (round is null)
            {
                return new RitualTickResult(claimed, skip.Count);
            }
            if (round.Failed)
            {
                skip.Add(round.RitualId);
                continue;
            }
            claimed++;
            foreach (var run in round.Runs)
            {
                await PublishAsync(run, cancellationToken);
            }
        }
    }

    private async Task<Round?> RoundAsync(Guid[] skip, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var claimed = (await connection.QueryAsync<(Guid Id, string Cron, DateTime NextDueAt, DateTime Now)>(
            new CommandDefinition(ClaimSql, new { skip }, transaction, cancellationToken: cancellationToken))).ToList();
        if (claimed.Count == 0)
        {
            return null;
        }
        var (id, cronText, nextDueAt, databaseNow) = claimed[0];
        try
        {
            var runs = await WriteAsync(transaction, id, cronText, Utc(nextDueAt), Utc(databaseNow), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new Round(id, false, runs);
        }
        catch (Exception failed) when (failed is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(failed, "Ritual {RitualId} could not be handled for {DueAt:O}; it stays due and is tried again on the next pass", id, nextDueAt);
            return new Round(id, true, []);
        }
    }

    private async Task<IReadOnlyList<RitualRunStarted>> WriteAsync(
        DbTransaction transaction, Guid id, string cronText, DateTimeOffset firstDue, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var count = 1;
        var previous = (DateTimeOffset?)null;
        var latest = firstDue;
        DateTimeOffset? following;
        while ((following = cron.Next(cronText, latest)) is { } after && after <= now)
        {
            previous = latest;
            latest = after;
            count++;
        }
        if (following is not { } next)
        {
            throw new InvalidOperationException($"The cron '{cronText}' has no time after {latest:O}.");
        }

        // The newest due time may start if it is no later than half the gap to the one after it, and at most 6 hours.
        var limit = TimeSpan.FromTicks(Math.Min(((next - latest) / 2).Ticks, LateLimitCap.Ticks));
        var mayStart = now - latest <= limit;
        var runs = new List<RitualRunStarted>();
        // The start comes first, so the starter sees the ritual's real last run, not the skipped run for the older times (decision D18).
        if (mayStart)
        {
            runs.Add(await starter.StartAsync(transaction, new RitualRunRequest(id, RitualRunTrigger.Schedule, latest, null), cancellationToken));
        }
        var missed = mayStart ? count - 1 : count;
        if (missed > 0)
        {
            var newestMissed = mayStart ? previous!.Value : latest;
            runs.Add(await starter.RecordMissedAsync(transaction, new RitualMissedRuns(id, newestMissed, missed, limit), cancellationToken));
        }
        var connection = transaction.Connection!;
        await connection.ExecuteAsync(new CommandDefinition(MoveOnSql, new { id, nextDueAt = next.ToUniversalTime() }, transaction, cancellationToken: cancellationToken));
        return runs;
    }

    // The run is committed; a failure to announce it is logged and does not undo it.
    private async Task PublishAsync(RitualRunStarted run, CancellationToken cancellationToken)
    {
        try
        {
            await starter.PublishAsync(run, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(failed, "Run {RunId} of ritual {RitualId} was written but could not be announced", run.RunId, run.RitualId);
        }
    }

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private sealed record Round(Guid RitualId, bool Failed, IReadOnlyList<RitualRunStarted> Runs);
}
