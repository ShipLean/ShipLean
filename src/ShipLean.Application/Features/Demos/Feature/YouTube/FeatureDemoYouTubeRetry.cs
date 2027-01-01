using Dapper;
using Npgsql;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;

namespace ShipLean.Application.Features.Demos.Feature.YouTube;

// DemoYouTubeRetry for a Feature's demo: a failed upload goes back to pending for the publisher. Who may ask is the caller's to check.
public sealed class FeatureDemoYouTubeRetry(NpgsqlDataSource dataSource, IFeatureDemoReader reader, IProjectEvents events) : IFeatureDemoYouTubeRetry
{
    public async Task<FeatureDemoDto> RetryAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var projectId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                """
                UPDATE feature_demo SET youtube_state = 'pending', youtube_failure = NULL, youtube_video_id = NULL,
                                        youtube_privacy = NULL, youtube_warning = NULL, youtube_attempted_at = NULL
                WHERE feature_id = @featureId AND youtube_state = 'failed' AND video_attachment_id IS NOT NULL
                RETURNING project_id
                """,
                new { featureId }, cancellationToken: cancellationToken))
                ?? throw ApiException.Conflict("The YouTube upload hasn't failed.");

            await events.PublishAsync(new FeatureDemoChanged(projectId, featureId));
        }

        return await reader.GetAsync(featureId, cancellationToken);
    }
}
