using System.Data.Common;
using System.Net;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Rituals;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Rituals.Runs;

// The one place that decides whether a run starts, is skipped or is blocked, and writes it down (C5). It runs on the caller's transaction,
// which holds the ritual's row lock, so the run and the session commit or roll back together; the caller commits and then calls PublishAsync.
// The rules look at the ritual's live session, never at the newest run row: a `missed` row written a moment ago must not hide a run that is
// still working, and the unique index on a ritual's live session decides a race between two starters.
public sealed class RitualRunStarter(
    IRitualSessions sessions,
    IAgentSessionStarter agentStarter,
    IProjectAgentSettings projectSettings,
    NpgsqlDataSource dataSource,
    IProjectEvents events,
    IUsageEvents usage,
    TimeProvider time) : IRitualRunStarter
{
    private const string RitualSql =
        """
        SELECT r.project_id AS ProjectId, r.name, r.prompt, r.connection_id AS ConnectionId, r.saved_by AS SavedBy, p.rituals_enabled AS RitualsEnabled
        FROM ritual r
        JOIN project p ON p.id = r.project_id
        WHERE r.id = @ritualId
        """;

    private const string MemberSql = "SELECT EXISTS (SELECT 1 FROM project_member WHERE project_id = @projectId AND user_id = @userId AND archived_at IS NULL)";

    private const string LiveSessionSql = $"SELECT state FROM agent_session WHERE ritual_id = @ritualId AND mode = 'ritual' AND state IN {AgentSessionStates.LiveSql} LIMIT 1";

    private const string InsertRunSql =
        """
        INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, started_by, acts_as, created_at, claimed_by_host, outcome, reason, agent_session_id)
        VALUES (@runId, @ritualId, @trigger, @scheduledFor, @startedBy, @actsAs, now(), @host, @outcome, @reason, @sessionId)
        """;

    // A missed run is written one microsecond before the database's now(): the scheduler may start a run and record the missed ones in one
    // transaction, where both rows would get the same now(). Lists sort by created_at DESC, id DESC, and the missed row's id is the later
    // version 7 id, so it would show as the newest run and hide the one that is working.
    private const string InsertMissedSql =
        """
        INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, acts_as, created_at, claimed_by_host, outcome, reason, missed_count, late_limit_minutes)
        VALUES (@runId, @ritualId, 'schedule', @scheduledFor, @actsAs, now() - interval '1 microsecond', @host, 'skipped', 'missed', @count, @lateLimitMinutes)
        """;

    private const string StartedBySql = "SELECT started_by FROM ritual_run WHERE id = @runId";

    private static readonly string Host = Dns.GetHostName();

    private sealed record RitualRow(Guid ProjectId, string Name, string Prompt, Guid? ConnectionId, Guid SavedBy, bool RitualsEnabled);

    public async Task<RitualRunStarted> StartAsync(DbTransaction transaction, RitualRunRequest request, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var ritual = await ReadRitualAsync(connection, transaction, request.RitualId, cancellationToken);
        var actsAs = request.StartedBy ?? ritual.SavedBy;
        var runId = Guid.CreateVersion7();

        if (await BlockAsync(connection, transaction, ritual, actsAs, cancellationToken) is { } blocked)
        {
            await InsertAsync(connection, transaction, runId, request, actsAs, RitualRunOutcome.Blocked, blocked, null, cancellationToken);
            return Written(ritual, request, runId, RitualRunOutcome.Blocked, blocked, null);
        }

        if (await LiveSessionReasonAsync(connection, transaction, request.RitualId, cancellationToken) is { } live)
        {
            await InsertAsync(connection, transaction, runId, request, actsAs, RitualRunOutcome.Skipped, live, null, cancellationToken);
            return Written(ritual, request, runId, RitualRunOutcome.Skipped, live, null);
        }

        // Past BlockAsync both are set: the ritual's own connection or the project's, and the repository.
        var settings = await projectSettings.GetAsync(ritual.ProjectId, cancellationToken);
        var sessionId = await sessions.StartAsync(
            transaction,
            new RitualSessionStart(
                request.RitualId, runId, ritual.ProjectId, ritual.Name, ritual.Prompt, request.ScheduledFor, actsAs,
                (ritual.ConnectionId ?? settings.ConnectionId)!.Value, settings.RepoUrl!, settings.BaseBranch),
            cancellationToken);
        if (sessionId is null)
        {
            // Another start won the slot: say what its session is doing. The session may have ended again since, and then the slot was still taken when we asked.
            var taken = await LiveSessionReasonAsync(connection, transaction, request.RitualId, cancellationToken) ?? RitualRunReason.StillRunning;
            await InsertAsync(connection, transaction, runId, request, actsAs, RitualRunOutcome.Skipped, taken, null, cancellationToken);
            return Written(ritual, request, runId, RitualRunOutcome.Skipped, taken, null);
        }

        await InsertAsync(connection, transaction, runId, request, actsAs, RitualRunOutcome.Started, null, sessionId, cancellationToken);
        return Written(ritual, request, runId, RitualRunOutcome.Started, null, sessionId);
    }

    public async Task<RitualRunStarted> RecordMissedAsync(DbTransaction transaction, RitualMissedRuns missed, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var ritual = await ReadRitualAsync(connection, transaction, missed.RitualId, cancellationToken);
        var runId = Guid.CreateVersion7();
        await connection.ExecuteAsync(new CommandDefinition(
            InsertMissedSql,
            new
            {
                runId,
                missed.RitualId,
                scheduledFor = missed.NewestScheduledFor.ToUniversalTime(),
                actsAs = ritual.SavedBy,
                host = Host,
                count = missed.Count,
                lateLimitMinutes = (int)missed.LateLimit.TotalMinutes,
            },
            transaction, cancellationToken: cancellationToken));
        return new RitualRunStarted(ritual.ProjectId, missed.RitualId, runId, RitualRunTrigger.Schedule, RitualRunOutcome.Skipped, RitualRunReason.Missed, null);
    }

    public async Task PublishAsync(RitualRunStarted started, CancellationToken cancellationToken)
    {
        await events.PublishAsync(new RitualChanged(started.ProjectId, started.RitualId));
        var manual = started.Trigger == RitualRunTrigger.Manual;
        var pressedBy = manual ? await ReadStartedByAsync(started.RunId, cancellationToken) : null;
        var properties = new Dictionary<string, object> { [UsageProps.Trigger] = manual ? "manual" : "schedule" };
        if (started.Reason is { } reason)
        {
            properties[UsageProps.Reason] = ReasonWire(reason);
        }

        usage.Track(new UsageEvent(
            UsageEventNames.RitualRunStarted,
            manual ? UsageSurface.Web : UsageSurface.System,
            pressedBy is { } user ? UsageActor.ForUser(user) : UsageActor.System,
            started.ProjectId,
            1,
            started.Outcome switch
            {
                RitualRunOutcome.Started => UsageOutcome.Ok,
                RitualRunOutcome.Skipped => UsageOutcome.Cancelled,
                _ => UsageOutcome.Error,
            },
            null,
            null,
            manual ? "api:Rituals.RunNow" : $"system:{nameof(RitualRunStarter)}",
            time.GetUtcNow(),
            properties));
    }

    private async Task<Guid?> ReadStartedByAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(StartedBySql, new { runId }, cancellationToken: cancellationToken));
    }

    private static async Task<RitualRow> ReadRitualAsync(DbConnection connection, DbTransaction transaction, Guid ritualId, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<RitualRow>(new CommandDefinition(RitualSql, new { ritualId }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Ritual not found.");

    // The rules that block, in order: Rituals is off, the person it acts as is no longer a member, no live connection, no repository.
    private async Task<RitualRunReason?> BlockAsync(DbConnection connection, DbTransaction transaction, RitualRow ritual, Guid actsAs, CancellationToken cancellationToken)
    {
        if (!ritual.RitualsEnabled)
        {
            return RitualRunReason.RitualsOff;
        }

        var member = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(MemberSql, new { ritual.ProjectId, userId = actsAs }, transaction, cancellationToken: cancellationToken));
        if (!member)
        {
            return RitualRunReason.ActorLeft;
        }

        return await agentStarter.PlanProjectAsync(ritual.ProjectId, ritual.ConnectionId, cancellationToken) switch
        {
            AgentStartBlock.NoConnection => RitualRunReason.NoConnection,
            AgentStartBlock.NoRepository => RitualRunReason.NoRepository,
            _ => null,
        };
    }

    private static async Task<RitualRunReason?> LiveSessionReasonAsync(DbConnection connection, DbTransaction transaction, Guid ritualId, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(LiveSessionSql, new { ritualId }, transaction, cancellationToken: cancellationToken)) switch
        {
            null => null,
            AgentSessionStates.InputRequired => RitualRunReason.WaitingForAnswer,
            _ => RitualRunReason.StillRunning,
        };

    private static Task InsertAsync(
        DbConnection connection, DbTransaction transaction, Guid runId, RitualRunRequest request, Guid actsAs, RitualRunOutcome outcome, RitualRunReason? reason, Guid? sessionId,
        CancellationToken cancellationToken)
        => connection.ExecuteAsync(new CommandDefinition(
            InsertRunSql,
            new
            {
                runId,
                request.RitualId,
                trigger = request.Trigger == RitualRunTrigger.Schedule ? "schedule" : "manual",
                scheduledFor = request.ScheduledFor?.ToUniversalTime(),
                startedBy = request.StartedBy,
                actsAs,
                host = Host,
                outcome = outcome.ToString().ToLowerInvariant(),
                reason = reason is { } r ? ReasonWire(r) : null,
                sessionId,
            },
            transaction, cancellationToken: cancellationToken));

    private static RitualRunStarted Written(RitualRow ritual, RitualRunRequest request, Guid runId, RitualRunOutcome outcome, RitualRunReason? reason, Guid? sessionId)
        => new(ritual.ProjectId, request.RitualId, runId, request.Trigger, outcome, reason, sessionId);

    // The wire name of a reason: its name in camelCase (stillRunning, noConnection and so on).
    private static string ReasonWire(RitualRunReason reason) => char.ToLowerInvariant(reason.ToString()[0]) + reason.ToString()[1..];
}
