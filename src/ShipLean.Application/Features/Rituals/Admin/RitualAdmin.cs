using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Rituals;
using ShipLean.Core;

namespace ShipLean.Application.Features.Rituals.Admin;

// Saves rituals and switches them. Every call checks project access, then the admin role, then the gate, then the body, then the ritual.
//
// The scheduler moves next_due_at in a transaction of its own, under a lock on the ritual's row. An edit and a switch therefore read the row
// FOR UPDATE inside the transaction that writes it: they see the due time as the last committed run left it, decide there whether the cron
// or the switch changed, and write before the lock is released. Nothing is decided from a read made before the lock, so an edit can't put
// back a due time that has already run. The clock they use is read by a statement of its own once the lock is held (a clock in the locking
// statement could be worked out before the wait).
public sealed class RitualAdmin(
    NpgsqlDataSource dataSource,
    IProjectAccess access,
    IRitualsGate gate,
    IRitualSchedules schedules,
    ICurrentUser currentUser,
    IViewerZone viewerZone,
    IProjectEvents events) : IRitualAdmin
{
    private const int MaxNameLength = 200;
    private const int MaxPromptLength = 20_000;
    private const string NoSchedule = "Choose a schedule.";

    public async Task<RitualFormDto> FormAsync(Guid projectId, Guid? ritualId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        var zone = viewerZone.Zone;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var now = await ClockAsync(connection, null, cancellationToken);
        var connections = (await connection.QueryAsync<RitualConnectionOptionDto>(new CommandDefinition(RitualAdminSql.Connections, cancellationToken: cancellationToken))).ToList();
        var defaultName = await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(RitualAdminSql.DefaultConnectionName, new { projectId }, cancellationToken: cancellationToken));
        RitualFormValuesDto? values = null;
        if (ritualId is { } id)
        {
            var row = await connection.QuerySingleOrDefaultAsync<RitualFormRow>(new CommandDefinition(RitualAdminSql.FormRitual, new { ritualId = id, projectId }, cancellationToken: cancellationToken))
                ?? throw RitualNotFound();
            values = new RitualFormValuesDto(row.Id, row.Name, row.Prompt, schedules.Read(row.Cron, now, zone), row.ConnectionId, row.Enabled);
        }

        return new RitualFormDto(DisplayDate.ZoneCity(zone), defaultName, connections, values);
    }

    public async Task<RitualSchedulePreviewDto> PreviewAsync(Guid projectId, RitualSchedule schedule, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        if (schedule is null)
        {
            return new RitualSchedulePreviewDto(NoSchedule, null, null, []);
        }

        var zone = viewerZone.Zone;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var now = await ClockAsync(connection, null, cancellationToken);
        return Shown(schedules.Preview(schedule, now, zone), now, zone);
    }

    public async Task<RitualSchedulePreviewDto> CheckNewAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var valid = await ValidateAsync(connection, body, cancellationToken);
        return Shown(valid.Preview, await ClockAsync(connection, null, cancellationToken), viewerZone.Zone);
    }

    public async Task<RitualCreatedDto> CreateAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var valid = await ValidateAsync(connection, body, cancellationToken);
        var id = Guid.CreateVersion7();
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var now = await ClockAsync(connection, transaction, cancellationToken);
            var nextDueAt = valid.Enabled ? FirstAfter(valid.Preview.NextRuns, now) : (DateTimeOffset?)null;
            await connection.ExecuteAsync(new CommandDefinition(
                RitualAdminSql.Insert,
                new { id, projectId, name = valid.Name, prompt = valid.Prompt, cron = valid.Preview.Cron, connectionId = valid.ConnectionId, enabled = valid.Enabled, nextDueAt, userId = currentUser.Id, now },
                transaction,
                cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }

        await events.PublishAsync(new RitualChanged(projectId, id));
        return new RitualCreatedDto(id);
    }

    public async Task UpdateAsync(Guid projectId, Guid ritualId, RitualPutDto body, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var valid = await ValidateAsync(connection, body, cancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var row = await LockAsync(connection, transaction, projectId, ritualId, cancellationToken);
            var nextDueAt = NextDueAfterEdit(row, valid, viewerZone.Zone);
            await connection.ExecuteAsync(new CommandDefinition(
                RitualAdminSql.Update,
                new { ritualId, name = valid.Name, prompt = valid.Prompt, cron = valid.Preview.Cron, connectionId = valid.ConnectionId, enabled = valid.Enabled, nextDueAt, userId = currentUser.Id, now = row.Now },
                transaction,
                cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }

        await events.PublishAsync(new RitualChanged(projectId, ritualId));
    }

    public async Task SetEnabledAsync(Guid projectId, Guid ritualId, bool enabled, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var row = await LockAsync(connection, transaction, projectId, ritualId, cancellationToken);
            if (row.Enabled == enabled)
            {
                return;
            }

            var nextDueAt = enabled ? FirstAfter(schedules.Preview(schedules.Read(row.Cron, row.Now, TimeZoneInfo.Utc), row.Now, TimeZoneInfo.Utc).NextRuns, row.Now) : (DateTimeOffset?)null;
            await connection.ExecuteAsync(new CommandDefinition(RitualAdminSql.Switch, new { ritualId, enabled, nextDueAt }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }

        await events.PublishAsync(new RitualChanged(projectId, ritualId));
    }

    // A switch of the ritual in the body follows the rules of the switch; a changed cron on a ritual that stays on is worked out again from the
    // moment of the lock; anything else keeps the due time the lock just showed.
    private DateTimeOffset? NextDueAfterEdit(LockedRitual row, ValidRitualBody valid, TimeZoneInfo zone)
    {
        if (!valid.Enabled)
        {
            return null;
        }

        if (row.Enabled && row.Cron == valid.Preview.Cron)
        {
            return row.NextDueAt;
        }

        return FirstAfter(Previewed(valid.Schedule, row.Now, zone).NextRuns, row.Now);
    }

    private static RitualSchedulePreviewDto Shown(RitualSchedulePreview preview, DateTimeOffset now, TimeZoneInfo zone)
        => new(
            preview.Error,
            preview.Cron,
            preview.Text,
            [.. preview.NextRuns.Select(at => new RitualNextRunDto(at, DisplayDate.NextClock(at, now, zone), DisplayDate.UtcDayClock(at)))]);

    private RitualSchedulePreview Previewed(RitualSchedule schedule, DateTimeOffset now, TimeZoneInfo zone)
    {
        var preview = schedules.Preview(schedule, now, zone);
        return preview.Error is null ? preview : throw ApiException.Validation(preview.Error, "schedule");
    }

    private async Task<ValidRitualBody> ValidateAsync(NpgsqlConnection connection, RitualPutDto body, CancellationToken cancellationToken)
    {
        var name = body.Name ?? string.Empty;
        if (name.Trim().Length == 0 || name.Length > MaxNameLength)
        {
            throw ApiException.Validation("A name is 1 to 200 characters.", "name");
        }

        var prompt = body.Prompt ?? string.Empty;
        if (prompt.Trim().Length == 0 || prompt.Length > MaxPromptLength)
        {
            throw ApiException.Validation("A prompt is 1 to 20,000 characters.", "prompt");
        }

        var schedule = body.Schedule ?? throw ApiException.Validation(NoSchedule, "schedule");
        var now = await ClockAsync(connection, null, cancellationToken);
        var preview = Previewed(schedule, now, viewerZone.Zone);
        if (body.ConnectionId is { } connectionId
            && !await connection.QuerySingleAsync<bool>(new CommandDefinition(RitualAdminSql.ConnectionIsLive, new { connectionId }, cancellationToken: cancellationToken)))
        {
            throw ApiException.Validation("This agent connection can't be used by this project.", "connectionId");
        }

        if (body.Enabled)
        {
            _ = FirstAfter(preview.NextRuns, now);
        }

        return new ValidRitualBody(name, prompt, schedule, body.ConnectionId, body.Enabled, preview);
    }

    // The first coming time after now. A schedule with none can't be switched on.
    private static DateTimeOffset FirstAfter(IReadOnlyList<DateTimeOffset> times, DateTimeOffset now)
    {
        var coming = times.Where(at => at > now).ToList();
        return coming.Count == 0 ? throw ApiException.Validation("This schedule has no coming time.", "schedule") : coming.Min();
    }

    private static async Task<DateTimeOffset> ClockAsync(NpgsqlConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
        => await connection.QuerySingleAsync<DateTimeOffset>(new CommandDefinition(RitualAdminSql.Clock, transaction: transaction, cancellationToken: cancellationToken));

    // not_found when the ritual is not in this project.
    private static async Task<LockedRitual> LockAsync(NpgsqlConnection connection, DbTransaction transaction, Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        var row = await connection.QuerySingleOrDefaultAsync<RitualRowLock>(new CommandDefinition(RitualAdminSql.Lock, new { ritualId, projectId }, transaction, cancellationToken: cancellationToken))
            ?? throw RitualNotFound();
        return new LockedRitual(row.Cron, row.Enabled, row.NextDueAt, await ClockAsync(connection, transaction, cancellationToken));
    }

    private static ApiException RitualNotFound() => ApiException.NotFound("Ritual not found.");

    private async Task RequireAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
