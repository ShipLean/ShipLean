using System.Data.Common;
using Npgsql;

namespace ShipLean.WebApi.Features.Mcp.Planning.Reports;

// The transaction of a report that moves no state (a move brings its own): the comment and the context row are saved
// together or not at all. Outside Features/Mcp/Tools, which holds no data access.
internal sealed class ReportOnlyWrite(NpgsqlDataSource dataSource)
{
    public async Task WriteAsync(Func<DbTransaction, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await write(transaction, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
