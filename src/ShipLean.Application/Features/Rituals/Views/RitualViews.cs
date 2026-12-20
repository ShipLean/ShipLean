using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Rituals;
using ShipLean.Core;

namespace ShipLean.Application.Features.Rituals.Views;

// Reads the rituals, their runs and their sessions from the database, and lets an admin mark a run as seen, answer it or stop it. Every call
// checks project access, then the role, then the gate. Replying and stopping go through IRitualSessions, which writes the session and
// announces it; marking as seen is this service's own write, so it announces RitualChanged itself.
public sealed class RitualViews(
    NpgsqlDataSource dataSource,
    IProjectAccess access,
    IRitualsGate gate,
    IRitualSchedules schedules,
    IRitualSessions sessions,
    IRitualSessionReads sessionReads,
    ICurrentUser currentUser,
    IViewerZone viewerZone,
    IProjectEvents events,
    TimeProvider time) : IRitualViews
{
    private const int PageSize = 20;
    private const int MaxReplyLength = 20_000;
    private const int NextRunsShown = 3;

    public async Task<RitualListDto> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var role = await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var (now, zone) = (time.GetUtcNow(), viewerZone.Zone);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<RitualListRow, RitualRunRow?, (RitualListRow Ritual, RitualRunRow? Run)>(
            new CommandDefinition(RitualViewSql.List, new { projectId }, cancellationToken: cancellationToken),
            (ritual, run) => (ritual, run),
            splitOn: "Id")).ToList();
        var connectionMissing = await connection.QuerySingleAsync<bool>(new CommandDefinition(RitualViewSql.ConnectionMissing, new { projectId }, cancellationToken: cancellationToken));
        return new RitualListDto(
            role == ProjectRole.Admin,
            DisplayDate.ZoneCity(zone),
            connectionMissing,
            [.. rows.Select(row => ListItem(row.Ritual, row.Run, role, now, zone))]);
    }

    public async Task<RitualMarkDto> MarkAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var role = await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        if (role != ProjectRole.Admin)
        {
            return new RitualMarkDto(0);
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return new RitualMarkDto(await connection.QuerySingleAsync<int>(new CommandDefinition(RitualViewSql.Mark, new { projectId }, cancellationToken: cancellationToken)));
    }

    public async Task<RitualDto> GetAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        var role = await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var (now, zone) = (time.GetUtcNow(), viewerZone.Zone);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ritual = await connection.QuerySingleOrDefaultAsync<RitualDetailRow>(new CommandDefinition(RitualViewSql.Detail, new { projectId, ritualId }, cancellationToken: cancellationToken))
            ?? throw RitualNotFound();
        return new RitualDto(
            ritual.Id,
            ritual.Name,
            ritual.Prompt,
            ritual.Enabled,
            role == ProjectRole.Admin,
            schedules.Describe(ritual.Cron, now, zone),
            DisplayDate.ZoneCity(zone),
            ritual.Cron,
            NextRuns(ritual, now, zone),
            new RitualRunsAsDto(ritual.SavedById, ritual.SavedByName, ritual.SavedByInitials, ritual.SavedByColour, ritual.SavedByPhotoUrl, ritual.SavedByIsMember, DisplayDate.ShortDay(ritual.SavedAt, now, zone)),
            new RitualConnectionDto(ritual.OwnConnectionName ?? ritual.ProjectConnectionName ?? "No agent connection", ritual.OwnConnectionName is null),
            ritual.RunCount,
            ritual.FirstRunAt is { } first ? DisplayDate.ShortDay(first, now, zone) : null);
    }

    public async Task<RitualRunsDto> RunsAsync(Guid projectId, Guid ritualId, Guid? before, CancellationToken cancellationToken)
    {
        var role = await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var zone = viewerZone.Zone;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RitualHeadAsync(connection, projectId, ritualId, cancellationToken);
        DateTimeOffset? beforeCreatedAt = null;
        if (before is { } beforeId)
        {
            beforeCreatedAt = await connection.QuerySingleOrDefaultAsync<DateTimeOffset?>(
                new CommandDefinition(RitualViewSql.BeforeRun, new { runId = beforeId, ritualId }, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound("Run not found.");
        }

        var rows = (await connection.QueryAsync<RitualRunRow>(new CommandDefinition(
            RitualViewSql.Page, new { ritualId, beforeCreatedAt, beforeId = before, take = PageSize + 1 }, cancellationToken: cancellationToken))).ToList();
        var page = rows.Take(PageSize).ToList();
        return new RitualRunsDto([.. page.Select(run => RitualRunDtos.From(run, role, zone))], rows.Count > PageSize ? page[^1].Id : null);
    }

    public async Task<RitualRunDetailDto> RunAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        var role = await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var (now, zone) = (time.GetUtcNow(), viewerZone.Zone);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var nextDueAt = await RitualHeadAsync(connection, projectId, ritualId, cancellationToken);
        var run = await connection.QuerySingleOrDefaultAsync<RitualRunRow>(new CommandDefinition(RitualViewSql.Run, new { runId, ritualId }, cancellationToken: cancellationToken))
            ?? throw RunNotFound();
        var session = run.SessionId is { } sessionId ? await sessionReads.ReadAsync(sessionId, role, cancellationToken) : null;
        var state = RitualRunTexts.State(run);
        return new RitualRunDetailDto(
            RitualRunDtos.From(run, role, zone),
            state == RitualRunState.NeedsInput ? run.Question : null,
            state == RitualRunState.Completed ? run.ClosingMessage : null,
            nextDueAt is { } due ? DisplayDate.NextClock(due, now, zone) : null,
            run.ActsAsName,
            session);
    }

    public async Task SeenAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var run = await RunHeadAsync(connection, projectId, ritualId, runId, cancellationToken);
        var marked = await connection.ExecuteAsync(new CommandDefinition(
            RitualViewSql.Seen, new { now = time.GetUtcNow(), userId = currentUser.Id, ritualId, runId, createdAt = run.CreatedAt }, cancellationToken: cancellationToken));
        if (marked > 0)
        {
            await events.PublishAsync(new RitualChanged(projectId, ritualId));
        }
    }

    public async Task ReplyAsync(Guid projectId, Guid ritualId, Guid runId, string text, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var run = await RunHeadAsync(connection, projectId, ritualId, runId, cancellationToken);
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxReplyLength)
        {
            throw ApiException.Validation("A reply is 1 to 20,000 characters.", "text");
        }

        if (run.SessionId is not { } sessionId || !await sessions.ReplyAsync(sessionId, currentUser.Id, text, cancellationToken))
        {
            throw ApiException.Conflict("This run isn't waiting for an answer.");
        }
    }

    public async Task StopAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var run = await RunHeadAsync(connection, projectId, ritualId, runId, cancellationToken);
        if (run.SessionId is not { } sessionId || !await sessions.StopAsync(sessionId, currentUser.Id, cancellationToken))
        {
            throw ApiException.Conflict("This run isn't live.");
        }
    }

    private RitualListItemDto ListItem(RitualListRow ritual, RitualRunRow? run, ProjectRole role, DateTimeOffset now, TimeZoneInfo zone) => new(
        ritual.RitualId,
        ritual.Name,
        schedules.Describe(ritual.Cron, now, zone),
        ritual.Enabled,
        ritual.NextDueAt,
        ritual.NextDueAt is { } due ? DisplayDate.NextClock(due, now, zone) : null,
        ritual.NextDueAt is { } utcDue ? DisplayDate.UtcClock(utcDue, zone) : null,
        run is null ? null : RitualRunDtos.LastRun(run, role, now, zone));

    // The next three due times of an enabled ritual, as the schedule service counts them from its cron.
    private IReadOnlyList<RitualNextRunDto> NextRuns(RitualDetailRow ritual, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (!ritual.Enabled)
        {
            return [];
        }

        var preview = schedules.Preview(schedules.Read(ritual.Cron, now, zone), now, zone);
        return [.. preview.NextRuns.Take(NextRunsShown).Select(at => new RitualNextRunDto(at, DisplayDate.NextClock(at, now, zone), DisplayDate.UtcDayClock(at)))];
    }

    private async Task<ProjectRole> RequireAsync(Guid projectId, ProjectRole minimum, CancellationToken cancellationToken)
    {
        var role = await access.RequireAsync(projectId, minimum, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return role;
    }

    // The ritual's next due time (null while it is off); not_found when the ritual is not in this project.
    private static async Task<DateTimeOffset?> RitualHeadAsync(NpgsqlConnection connection, Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<DateTimeOffset?>(new CommandDefinition(RitualViewSql.RitualHead, new { projectId, ritualId }, cancellationToken: cancellationToken))).ToList();
        return rows.Count == 1 ? rows[0] : throw RitualNotFound();
    }

    private static async Task<RunHead> RunHeadAsync(NpgsqlConnection connection, Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        await RitualHeadAsync(connection, projectId, ritualId, cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<RunHead>(new CommandDefinition(RitualViewSql.RunSession, new { runId, ritualId }, cancellationToken: cancellationToken))
            ?? throw RunNotFound();
    }

    private static ApiException RitualNotFound() => ApiException.NotFound("Ritual not found.");

    private static ApiException RunNotFound() => ApiException.NotFound("Run not found.");

    private sealed record RunHead(Guid? SessionId, DateTimeOffset CreatedAt);
}
