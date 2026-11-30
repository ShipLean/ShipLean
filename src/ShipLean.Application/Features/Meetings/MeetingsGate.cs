using Dapper;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed class MeetingsGate(NpgsqlDataSource dataSource) : IMeetingsGate
{
    public async Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (!await IsEnabledAsync(projectId, cancellationToken))
        {
            throw ApiException.MeetingsDisabled("Meetings are turned off for this project. A project admin can turn them on in Settings.");
        }
    }

    public async Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(
            "SELECT meetings_enabled FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Project not found.");
    }
}
