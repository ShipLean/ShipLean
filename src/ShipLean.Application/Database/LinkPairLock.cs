using System.Data.Common;
using Dapper;

namespace ShipLean.Application.Database;

// Serialises writers of links between the same two work items. A Related link with a meeting at either end is one link whichever
// end makes it, and no unique constraint can say so (the rows hold source and target, and "a meeting at either end" is another
// table), so every writer takes this transaction-scoped advisory lock on the unordered pair before it checks and inserts. The key
// hashes least(a, b) and greatest(a, b), so both directions take the same lock. It is released at commit or rollback.
public static class LinkPairLock
{
    public static Task AcquireAsync(DbConnection connection, DbTransaction transaction, Guid first, Guid second, CancellationToken cancellationToken)
        => connection.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_xact_lock(hashtextextended('work_item_link:' || least(@first::text, @second::text) || ':' || greatest(@first::text, @second::text), 0))",
            new { first, second }, transaction, cancellationToken: cancellationToken));
}
