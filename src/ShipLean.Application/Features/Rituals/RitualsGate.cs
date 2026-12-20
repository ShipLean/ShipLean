using Dapper;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals;

public sealed class RitualsGate(NpgsqlDataSource dataSource) : IRitualsGate
{
    public async Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (!await IsEnabledAsync(projectId, cancellationToken))
        {
            throw ApiException.RitualsDisabled("Rituals are turned off for this project. A project admin can turn them on in Settings.");
        }
    }

    public async Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(
            "SELECT rituals_enabled FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Project not found.");
    }
}
