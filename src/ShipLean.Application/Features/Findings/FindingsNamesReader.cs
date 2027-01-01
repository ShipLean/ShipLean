using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Names;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsNamesReader(IProjectAccess access, IFindingsGate gate, NpgsqlDataSource dataSource) : IFindingsNames
{
    // The "C" collation, so that the order doesn't depend on the database's locale.
    private const string NamesSql =
        """SELECT source, name FROM finding_name WHERE project_id = @projectId ORDER BY source, name COLLATE "C" """;

    public async Task<IReadOnlyList<FindingsNameDto>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var names = await connection.QueryAsync<FindingsNameDto>(
            new CommandDefinition(NamesSql, new { projectId }, cancellationToken: cancellationToken));
        return names.AsList();
    }
}
