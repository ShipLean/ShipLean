using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Runs;

// Run now (C4): access, then the admin role, then the gate. Then the ritual's row is locked, so two presses and a scheduled start take turns, the
// minute since the last Run now is checked with the database's clock, and the run starter starts the run as the admin who pressed it. A run
// that starts, or is blocked, is committed (a blocked run stays in the list); one that is skipped changes nothing, because a run is already
// live and the person is told so. FOR NO KEY UPDATE locks out the other starters but not the foreign-key check of a session insert.
public sealed class RitualRunNow(IProjectAccess access, IRitualsGate gate, ICurrentUser currentUser, NpgsqlDataSource dataSource, IRitualRunStarter starter) : IRitualRunNow
{
    private const string LockSql = "SELECT id FROM ritual WHERE id = @ritualId AND project_id = @projectId FOR NO KEY UPDATE";

    private const string TooSoonSql =
        "SELECT EXISTS (SELECT 1 FROM ritual_run WHERE ritual_id = @ritualId AND trigger = 'manual' AND created_at > now() - interval '1 minute')";

    public async Task<RitualRunNowDto> RunAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(LockSql, new { ritualId, projectId }, transaction, cancellationToken: cancellationToken)) is null)
        {
            throw ApiException.NotFound("Ritual not found.");
        }

        if (await connection.ExecuteScalarAsync<bool>(new CommandDefinition(TooSoonSql, new { ritualId }, transaction, cancellationToken: cancellationToken)))
        {
            throw ApiException.RateLimited("This ritual was run a moment ago. Wait a minute and try again.");
        }

        var started = await starter.StartAsync(transaction, new RitualRunRequest(ritualId, RitualRunTrigger.Manual, null, currentUser.Id), cancellationToken);
        if (started.Outcome == RitualRunOutcome.Skipped)
        {
            throw ApiException.Conflict(started.Reason == RitualRunReason.WaitingForAnswer ? "This ritual is waiting for an answer." : "This ritual is already running.");
        }

        await transaction.CommitAsync(cancellationToken);
        await starter.PublishAsync(started, cancellationToken);
        return started.Outcome == RitualRunOutcome.Started
            ? new RitualRunNowDto(started.RunId)
            : throw ApiException.Blocked(BlockedMessage(started.Reason));
    }

    private static string BlockedMessage(RitualRunReason? reason) => reason switch
    {
        RitualRunReason.NoConnection => AgentStartMessages.For(AgentStartBlock.NoConnection),
        RitualRunReason.NoRepository => AgentStartMessages.For(AgentStartBlock.NoRepository),
        RitualRunReason.RitualsOff => "Rituals are turned off for this project. A project admin can turn them on in Settings.",
        _ => "You are no longer a member of this project.",
    };
}
