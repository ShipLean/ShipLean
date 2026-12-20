using System.Data.Common;
using Dapper;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Rituals;

namespace ShipLean.TestSupport.Rituals;

// IRitualRunStarter for the scheduler's tests: StartAsync inserts one plain ritual_run on the caller's transaction, so a test can count
// the runs a scheduler tick wrote and see them roll back with it. It applies no start rules and starts no session, so the run is never
// Started: it is Skipped with reason StillRunning by default, or Blocked with a reason the test names. RecordMissedAsync writes the
// skipped `missed` run. The run acts as the ritual's saved_by. PublishAsync records what it was given and publishes nothing.
public sealed class RowWritingRitualRunStarter(RitualRunOutcome outcome = RitualRunOutcome.Skipped, RitualRunReason reason = RitualRunReason.StillRunning) : IRitualRunStarter
{
    private readonly List<RitualRunStarted> _published = [];

    public IReadOnlyList<RitualRunStarted> Published => _published;

    public async Task<RitualRunStarted> StartAsync(DbTransaction transaction, RitualRunRequest request, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var runId = Guid.CreateVersion7();
        var ritual = await connection.QuerySingleAsync<(Guid ProjectId, Guid SavedBy)>(new CommandDefinition(
            "SELECT project_id AS ProjectId, saved_by AS SavedBy FROM ritual WHERE id = @ritualId", new { request.RitualId }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, started_by, acts_as, created_at, claimed_by_host, outcome, reason)
            VALUES (@runId, @ritualId, @trigger, @scheduledFor, @startedBy, @actsAs, now(), 'test', @outcome, @reason)
            """,
            new
            {
                runId,
                request.RitualId,
                trigger = request.Trigger == RitualRunTrigger.Schedule ? "schedule" : "manual",
                scheduledFor = request.ScheduledFor?.ToUniversalTime(),
                startedBy = request.StartedBy,
                actsAs = request.StartedBy ?? ritual.SavedBy,
                outcome = Wire(outcome),
                reason = Wire(reason),
            },
            transaction,
            cancellationToken: cancellationToken));
        return new RitualRunStarted(ritual.ProjectId, request.RitualId, runId, request.Trigger, outcome, reason, null);
    }

    public async Task<RitualRunStarted> RecordMissedAsync(DbTransaction transaction, RitualMissedRuns missed, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var runId = Guid.CreateVersion7();
        var ritual = await connection.QuerySingleAsync<(Guid ProjectId, Guid SavedBy)>(new CommandDefinition(
            "SELECT project_id AS ProjectId, saved_by AS SavedBy FROM ritual WHERE id = @ritualId", new { missed.RitualId }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, acts_as, created_at, claimed_by_host, outcome, reason, missed_count, late_limit_minutes)
            VALUES (@runId, @ritualId, 'schedule', @scheduledFor, @actsAs, now(), 'test', 'skipped', 'missed', @count, @lateLimitMinutes)
            """,
            new
            {
                runId,
                missed.RitualId,
                scheduledFor = missed.NewestScheduledFor.ToUniversalTime(),
                actsAs = ritual.SavedBy,
                count = missed.Count,
                lateLimitMinutes = (int)missed.LateLimit.TotalMinutes,
            },
            transaction,
            cancellationToken: cancellationToken));
        return new RitualRunStarted(ritual.ProjectId, missed.RitualId, runId, RitualRunTrigger.Schedule, RitualRunOutcome.Skipped, RitualRunReason.Missed, null);
    }

    public Task PublishAsync(RitualRunStarted started, CancellationToken cancellationToken)
    {
        _published.Add(started);
        return Task.CompletedTask;
    }

    private static string Wire(RitualRunOutcome value) => value switch
    {
        RitualRunOutcome.Skipped => "skipped",
        RitualRunOutcome.Blocked => "blocked",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "A plain run row is skipped or blocked: a started run needs a session."),
    };

    private static string Wire(RitualRunReason value) => char.ToLowerInvariant(value.ToString()[0]) + value.ToString()[1..];
}
