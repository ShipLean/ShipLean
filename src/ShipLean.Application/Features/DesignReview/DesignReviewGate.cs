using Dapper;
using Npgsql;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview;

public sealed class DesignReviewGate(NpgsqlDataSource dataSource) : IDesignReviewGate
{
    public async Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (!await IsEnabledAsync(projectId, cancellationToken))
        {
            throw ApiException.DesignReviewDisabled("Design review is turned off for this project. A project admin can turn it on in Settings, with Design on.");
        }
    }

    public async Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(
            "SELECT design_enabled AND design_review_enabled FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Project not found.");
    }
}
