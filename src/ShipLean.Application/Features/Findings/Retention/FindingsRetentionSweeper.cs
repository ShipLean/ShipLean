using Dapper;
using Npgsql;

namespace ShipLean.Application.Features.Findings.Retention;

// The one place that deletes rows for good (SHIP-3260 D7, D13): findings older than 13 months. They are counts from other apps, not
// something a person made here. The names and installations they were stored under stay. A row exactly 13 months old stays too.
public sealed class FindingsRetentionSweeper(NpgsqlDataSource dataSource, TimeProvider clock)
{
    // Each chunk is a statement, and so a transaction, of its own. SKIP LOCKED: two copies of the server take different rows
    // instead of waiting for each other. An array, not IN: Postgres then finds the rows by their id instead of reading the
    // whole table for every chunk.
    private const string DeleteChunk = """
        DELETE FROM finding
        WHERE id = ANY(ARRAY(SELECT id FROM finding WHERE at < @limit ORDER BY at LIMIT @chunkSize FOR UPDATE SKIP LOCKED))
        """;

    // Returns how many findings it deleted.
    public async Task<int> SweepAsync(int chunkSize, CancellationToken cancellationToken)
    {
        var limit = clock.GetUtcNow().AddMonths(-13);
        var total = 0;
        int deleted;
        do
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            deleted = await connection.ExecuteAsync(new CommandDefinition(DeleteChunk, new { limit, chunkSize }, cancellationToken: cancellationToken));
            total += deleted;
        }
        while (deleted > 0);

        return total;
    }
}
