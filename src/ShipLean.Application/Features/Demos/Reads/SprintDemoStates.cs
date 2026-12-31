using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Reads;

// ISprintDemoStates over the sprint's demo_ columns and its demo item's latest session: the status SprintDemoReader would give,
// without opening the video, script and chapters files. The status does not depend on the session's end reason, so none is read.
public sealed class SprintDemoStates(NpgsqlDataSource dataSource, IProjectAccess access, TimeProvider time) : ISprintDemoStates
{
    public async Task<SprintDemoStatus> StatusAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<StatusRow>(new CommandDefinition(
            """
            SELECT project_id AS projectId, rollover_status AS rolloverStatus, demo_work_item_id AS demoWorkItemId, demo_requested_at AS requestedAt,
                   demo_blocked_message AS blockedMessage, demo_delivered_at AS deliveredAt, demo_upload_expires_at AS uploadExpiresAt
            FROM sprint WHERE id = @sprintId
            """,
            new { sprintId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("That sprint was not found.");
        await access.RequireAsync(row.ProjectId, ProjectRole.Member, cancellationToken);

        var session = row.DemoWorkItemId is { } itemId ? await SprintDemoLatestSession.ReadAsync(connection, itemId, cancellationToken) : null;
        var facts = new SprintDemoFacts(
            row.RolloverStatus == "decided", row.RequestedAt, row.BlockedMessage, session is { Live: true }, row.DeliveredAt, row.UploadExpiresAt,
            session?.State, session?.EndedAt, null, null, null);
        return SprintDemoStatusRule.Decide(facts, time.GetUtcNow()).Status;
    }

    public async Task<Guid?> NewestClosedWithoutVideoAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            """
            SELECT id FROM sprint
            WHERE project_id = @projectId AND archived_at IS NULL AND rollover_status = 'decided' AND demo_delivered_at IS NULL
            ORDER BY end_date DESC LIMIT 1
            """,
            new { projectId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> WaitsForAnalysisAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM sprint WHERE id = @sprintId AND archived_at IS NULL AND demo_waits_for_analysis)",
            new { sprintId }, cancellationToken: cancellationToken));
    }

    private sealed record StatusRow(
        Guid ProjectId,
        string? RolloverStatus,
        Guid? DemoWorkItemId,
        DateTimeOffset? RequestedAt,
        string? BlockedMessage,
        DateTimeOffset? DeliveredAt,
        DateTimeOffset? UploadExpiresAt);
}
