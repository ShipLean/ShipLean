using Dapper;
using Npgsql;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.WorkItems.Reads.Estimates;

// The estimate of items (SHIP-177 contract C2). The sums come from the work_item_estimates SQL function; this adds the item's
// own number and state.
public sealed class TokenEstimates(NpgsqlDataSource dataSource) : ITokenEstimates
{
    // One command, however many items: no row at all means the project doesn't estimate in tokens.
    private const string Sql =
        """
        SELECT a.id, CASE WHEN w.type NOT IN ('bau', 'meeting') THEN w.estimate_tokens END AS own,
               coalesce(s.category IN ('completed', 'removed'), false) AS done, e.child_sum AS childSum,
               coalesce(e.open_left, 0) AS openLeft, coalesce(e.unestimated, 0) AS unestimated
        FROM project p
        CROSS JOIN unnest(@ids) a(id)
        LEFT JOIN work_item w ON w.id = a.id AND w.project_id = p.id
        LEFT JOIN state s ON s.id = w.state_id
        LEFT JOIN work_item_estimates(p.id, @ids) e ON e.root_id = a.id
        WHERE p.id = @projectId AND p.estimate_unit = 'tokens'
        """;

    public async Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ForAsync(connection, null, projectId, itemIds, cancellationToken);
    }

    // For a caller that holds a connection already, so that a request never takes a second one. Inside a transaction it also
    // sees what that transaction wrote.
    public async Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
    {
        if (itemIds.Count == 0)
        {
            return await UnitAsync(connection, transaction, projectId, cancellationToken) == EstimateUnit.Tokens ? new Dictionary<Guid, TokenEstimateDto>() : null;
        }

        var command = new CommandDefinition(Sql, new { projectId, ids = itemIds.Distinct().ToArray() }, transaction, cancellationToken: cancellationToken);
        var rows = (await connection.QueryAsync<Row>(command)).ToList();
        return rows.Count == 0 ? null : rows.ToDictionary(r => r.Id, r => From(r.Own, r.Done, r.ChildSum, r.OpenLeft, r.Unestimated));
    }

    public async Task<EstimateUnit> UnitAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await UnitAsync(connection, null, projectId, cancellationToken);
    }

    private static async Task<EstimateUnit> UnitAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid projectId, CancellationToken cancellationToken)
    {
        var command = new CommandDefinition(
            "SELECT estimate_unit = 'tokens' FROM project WHERE id = @projectId", new { projectId }, transaction, cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(command) ? EstimateUnit.Tokens : EstimateUnit.Points;
    }

    // Shared with the in-memory version, so both say the same about an item's own number.
    public static TokenEstimateDto From(long? own, bool done, long? childSum, long openLeft, int unestimated)
    {
        // A closed or removed item with its own estimate has nothing left of it.
        var ownLeft = done ? 0 : own;
        var left = own is null ? openLeft : ownLeft ?? 0;
        var sumOver = own is { } limit && childSum is { } sum && sum * 4 > limit * 5;
        return new TokenEstimateDto(own, childSum, left, unestimated, sumOver);
    }

    private sealed record Row(Guid Id, long? Own, bool Done, long? ChildSum, long OpenLeft, int Unestimated);
}
