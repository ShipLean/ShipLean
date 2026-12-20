using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Arranges one ritual and its runs with parameterised SQL and returns their ids, so a test can hold a ritual in any state without the
// writers. new RitualSeeds(projectId) is a ritual: by default on, "0 19 * * 0-4", the project's connection, saved by Joel, due tomorrow;
// a ritual that is off has no due time, as the table requires. InsertRunAsync is a run on a ritual in any outcome, and
// InsertStartedRunAsync a started run with its session (AgentSessionSeeds.ForRitual) in any session state. The seed's own rituals are
// SeedIds.Rituals.
public sealed class RitualSeeds(Guid projectId)
{
    private static int _runCounter;

    private Guid _id = Guid.CreateVersion7();
    private string _name = "Seeded ritual";
    private string _prompt = "Check this repository for outdated packages.";
    private string _cron = "0 19 * * 0-4";
    private Guid? _connectionId;
    private bool _enabled = true;
    private DateTimeOffset? _nextDueAt;
    private Guid _savedBy = SeedIds.Users.Joel;

    public RitualSeeds WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public RitualSeeds WithName(string name)
    {
        _name = name;
        return this;
    }

    public RitualSeeds WithPrompt(string prompt)
    {
        _prompt = prompt;
        return this;
    }

    // Five fields, UTC.
    public RitualSeeds WithCron(string cron)
    {
        _cron = cron;
        return this;
    }

    // Null: the project's connection.
    public RitualSeeds WithConnection(Guid? connectionId)
    {
        _connectionId = connectionId;
        return this;
    }

    public RitualSeeds WithEnabled(bool enabled)
    {
        _enabled = enabled;
        return this;
    }

    // Only for a ritual that is on; the default is a day from now.
    public RitualSeeds WithNextDueAt(DateTimeOffset nextDueAt)
    {
        _nextDueAt = nextDueAt;
        return this;
    }

    public RitualSeeds WithSavedBy(Guid userId)
    {
        _savedBy = userId;
        return this;
    }

    public async Task<Guid> InsertAsync(NpgsqlConnection connection)
    {
        var now = TimeProvider.System.GetUtcNow().ToUniversalTime();
        await connection.ExecuteAsync(
            """
            INSERT INTO ritual (id, project_id, name, prompt, cron, connection_id, enabled, next_due_at, saved_by, saved_at, created_at)
            VALUES (@id, @projectId, @name, @prompt, @cron, @connectionId, @enabled, @nextDueAt, @savedBy, @now, @now)
            """,
            new
            {
                id = _id,
                projectId,
                name = _name,
                prompt = _prompt,
                cron = _cron,
                connectionId = _connectionId,
                enabled = _enabled,
                nextDueAt = _enabled ? (_nextDueAt ?? now.AddDays(1)).ToUniversalTime() : (DateTimeOffset?)null,
                savedBy = _savedBy,
                now,
            });
        return _id;
    }

    // A run that did not start: outcome skipped (reason stillRunning, waitingForAnswer or missed) or blocked (noConnection, noRepository,
    // ritualsOff or actorLeft). trigger is schedule or manual; a scheduled run has a scheduledFor (unique per ritual: the default is
    // a distinct time in the past), a manual one a startedBy (default Joel). A missed run carries missedCount and lateLimitMinutes (defaults 1 and 120).
    // seenAt and seenBy mark the run opened by an admin.
    public static async Task<Guid> InsertRunAsync(
        NpgsqlConnection connection,
        Guid ritualId,
        string outcome = "skipped",
        string reason = "stillRunning",
        string trigger = "schedule",
        DateTimeOffset? scheduledFor = null,
        DateTimeOffset? createdAt = null,
        Guid? startedBy = null,
        Guid? actsAs = null,
        int? missedCount = null,
        int? lateLimitMinutes = null,
        DateTimeOffset? seenAt = null,
        Guid? seenBy = null)
    {
        var created = (createdAt ?? TimeProvider.System.GetUtcNow().AddSeconds(-Interlocked.Increment(ref _runCounter))).ToUniversalTime();
        return await InsertRowAsync(connection, ritualId, outcome, reason, trigger, scheduledFor, created, startedBy, actsAs, missedCount, lateLimitMinutes, seenAt, seenBy, null);
    }

    // A started run: its session is a ritual session (AgentSessionSeeds.ForRitual) in sessionState (submitted, working, inputRequired,
    // completed, failed, canceled or stale) on connectionId. Returns the run and its session.
    public static async Task<(Guid RunId, Guid SessionId)> InsertStartedRunAsync(
        NpgsqlConnection connection,
        Guid ritualId,
        Guid connectionId,
        string sessionState = "working",
        string trigger = "schedule",
        DateTimeOffset? scheduledFor = null,
        DateTimeOffset? createdAt = null,
        Guid? startedBy = null,
        Guid? actsAs = null,
        DateTimeOffset? seenAt = null,
        Guid? seenBy = null)
    {
        var created = (createdAt ?? TimeProvider.System.GetUtcNow().AddSeconds(-Interlocked.Increment(ref _runCounter))).ToUniversalTime();
        var sessionId = await AgentSessionSeeds.ForRitual(ritualId, connectionId).WithState(sessionState).WithCreatedAt(created).InsertAsync(connection);
        var runId = await InsertRowAsync(connection, ritualId, "started", null, trigger, scheduledFor, created, startedBy, actsAs, null, null, seenAt, seenBy, sessionId);
        return (runId, sessionId);
    }

    private static async Task<Guid> InsertRowAsync(
        NpgsqlConnection connection,
        Guid ritualId,
        string outcome,
        string? reason,
        string trigger,
        DateTimeOffset? scheduledFor,
        DateTimeOffset created,
        Guid? startedBy,
        Guid? actsAs,
        int? missedCount,
        int? lateLimitMinutes,
        DateTimeOffset? seenAt,
        Guid? seenBy,
        Guid? sessionId)
    {
        var manual = trigger == "manual";
        var missed = reason == "missed";
        var id = Guid.CreateVersion7();
        await connection.ExecuteAsync(
            """
            INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, started_by, acts_as, created_at, claimed_by_host, outcome, reason, missed_count,
                                    late_limit_minutes, agent_session_id, seen_at, seen_by)
            VALUES (@id, @ritualId, @trigger, @scheduledFor, @startedBy, @actsAs, @created, 'seed', @outcome, @reason, @missedCount, @lateLimitMinutes,
                    @sessionId, @seenAt, @seenBy)
            """,
            new
            {
                id,
                ritualId,
                trigger,
                scheduledFor = manual ? (DateTimeOffset?)null : (scheduledFor ?? created).ToUniversalTime(),
                startedBy = manual ? startedBy ?? SeedIds.Users.Joel : (Guid?)null,
                actsAs = actsAs ?? SeedIds.Users.Joel,
                created,
                outcome,
                reason,
                missedCount = missed ? missedCount ?? 1 : (int?)null,
                lateLimitMinutes = missed ? lateLimitMinutes ?? 120 : (int?)null,
                sessionId,
                seenAt = seenAt?.ToUniversalTime(),
                seenBy,
            });
        return id;
    }
}
