using Dapper;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Meetings;

// The meeting's ID in the tool it came from (SHIP-2418): at most one meeting that is not removed has it in a project. The project is on
// work_item, so no index can hold that rule (a clash is external_id_taken, 409); the check runs while the transaction holds the project row, which every add already takes.
public sealed partial class MeetingStore
{
    private const int MaxExternalIdLength = 255;

    private const string LockProjectSql = "SELECT 1 FROM project WHERE id = @projectId FOR UPDATE";

    private const string ExternalIdOwnerSql = """
        SELECT w.key
        FROM meeting m
        JOIN work_item w ON w.id = m.work_item_id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.project_id = @projectId AND m.external_id = @externalId AND m.work_item_id <> @id
        LIMIT 1
        """;

    // Trimmed; blank is none.
    private static string? ExternalIdOf(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateExternalId(string? externalId)
    {
        if (externalId is { Length: > MaxExternalIdLength })
        {
            throw ApiException.Validation($"An external ID can be at most {MaxExternalIdLength} characters.", "externalId");
        }
    }

    // The caller's transaction must hold the project row (LockProjectSql, or the key reservation of an add).
    private async Task RequireExternalIdFreeAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid projectId, Guid id, string externalId, string action, CancellationToken cancellationToken)
    {
        var owner = await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            ExternalIdOwnerSql, new { projectId, externalId, id }, transaction, cancellationToken: cancellationToken));
        if (owner is null)
        {
            return;
        }

        if (action == AddAction)
        {
            Track(UsageEventNames.MeetingDuplicateRefused, projectId, action);
        }

        throw ApiException.ExternalIdTaken($"{owner} already has the external ID {externalId}.");
    }
}
