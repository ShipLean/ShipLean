using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Application.Features.Demos.Feature.Runs;

// A Feature's demo waits for that Feature's retro analysis (D16). The button holds it; the analysis writer releases it.
public sealed class FeatureDemoGate(
    NpgsqlDataSource dataSource,
    ISprintsGate sprints,
    FeatureDemoRunStarter starter,
    IAgentSessionStarter sessions,
    IProjectEvents events,
    ILogger<FeatureDemoGate> logger) : IFeatureDemoGate
{
    public const string WaitingMessage = "Waiting for this Feature's retro analysis. Ask an agent to run it. The demo starts by itself when the analysis is saved.";
    public const string RequesterLeftMessage = SprintDemoGate.RequesterLeftMessage;
    public const string FailedMessage = "The demo could not be started. Start it again from the Feature's Demo page.";

    private const string Finished =
        "EXISTS (SELECT 1 FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = @featureId AND s.category = 'completed')";

    // An analysis of this Feature, not of one under it, saved since it finished.
    private const string HasAnalysis =
        """
        EXISTS (
            SELECT 1 FROM retro_analysis a JOIN work_item w ON w.id = a.feature_id JOIN state s ON s.id = w.state_id
            WHERE a.feature_id = @featureId AND a.scope_kind = 'feature' AND a.archived_at IS NULL AND s.category = 'completed' AND a.created_at >= w.state_changed_at)
        """;

    private const string Ready = "SELECT " + HasAnalysis;

    // Reopened, or back in sprints: the request is forgotten. The video and the link stay.
    private const string Drop =
        """
        UPDATE feature_demo SET requested_by = NULL, requested_via = NULL, requested_at = NULL, waits_for_analysis = false, blocked_message = NULL
        WHERE feature_id = @featureId AND project_id = @projectId AND waits_for_analysis AND (@sprintsOn OR NOT
        """ + " " + Finished + ")";

    // Ready is part of the claim: a release for an analysis from before the Feature finished leaves the demo waiting.
    private const string Claim =
        """
        UPDATE feature_demo SET waits_for_analysis = false, blocked_message = NULL
        WHERE feature_id = @featureId AND project_id = @projectId AND waits_for_analysis AND
        """ + " " + HasAnalysis
        + " RETURNING requested_by AS userId, requested_via AS via, (SELECT title FROM work_item WHERE id = feature_id) AS title";

    private const string Member = "SELECT EXISTS (SELECT 1 FROM project_member WHERE project_id = @projectId AND user_id = @userId AND archived_at IS NULL)";

    // A refusal is not stored over a demo that another start is already making.
    private const string Refuse =
        """
        UPDATE feature_demo d SET blocked_message = @message
        WHERE d.feature_id = @featureId AND NOT EXISTS (
            SELECT 1 FROM agent_session a WHERE a.work_item_id = d.work_item_id AND a.mode <> 'design' AND a.state IN
        """ + " " + AgentSessionLiveStates.Sql + ")";

    public async Task<bool> IsReadyAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Ready, new { featureId }, cancellationToken: cancellationToken));
    }

    public async Task ReleaseAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken = default)
    {
        try
        {
            var sprintsOn = await sprints.IsEnabledAsync(projectId, cancellationToken);
            Claimed? claimed = null;
            int dropped;
            await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            {
                dropped = await connection.ExecuteAsync(new CommandDefinition(Drop, new { featureId, projectId, sprintsOn }, cancellationToken: cancellationToken));
                if (!sprintsOn)
                {
                    claimed = await connection.QuerySingleOrDefaultAsync<Claimed>(new CommandDefinition(Claim, new { featureId, projectId }, cancellationToken: cancellationToken));
                }
            }

            if (dropped > 0)
            {
                await events.PublishAsync(new FeatureDemoChanged(projectId, featureId));
            }

            if (claimed is not null)
            {
                await StartAsync(projectId, featureId, claimed, cancellationToken);
            }
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "Releasing the demo of Feature {FeatureId} failed", featureId);
        }
    }

    // The claim is won: start as the person who asked. A failure is stored on the demo, not thrown.
    private async Task StartAsync(Guid projectId, Guid featureId, Claimed claimed, CancellationToken cancellationToken)
    {
        try
        {
            await events.PublishAsync(new FeatureDemoChanged(projectId, featureId));
            var message = await TryStartAsync(projectId, featureId, claimed, cancellationToken);
            if (message is not null)
            {
                await RefuseAsync(projectId, featureId, message, cancellationToken);
            }
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "The waiting demo of Feature {FeatureId} could not be started", featureId);
            await RefuseAsync(projectId, featureId, FailedMessage, CancellationToken.None);
        }
    }

    // The message that says why nothing started, or null. The wait has no limit, so the requester may have left the project.
    private async Task<string?> TryStartAsync(Guid projectId, Guid featureId, Claimed claimed, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            if (!await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Member, new { projectId, userId = claimed.UserId }, cancellationToken: cancellationToken)))
            {
                return RequesterLeftMessage;
            }
        }

        var (message, baseUrl) = await SprintDemoAutomaticRun.CheckAsync(dataSource, sessions, projectId, cancellationToken);
        if (message is not null)
        {
            return message;
        }

        var itemId = await starter.GetOrCreateItemAsync(projectId, featureId, claimed.Title, cancellationToken);
        var link = new DemoRunLink(projectId, itemId, claimed.UserId, null, "ShipLean", baseUrl);
        var outcome = await starter.StartSessionAsync(link, featureId, claimed.Via, cancellationToken);
        return outcome.Block is { } refused and not AgentStartBlock.LiveSession ? AgentStartMessages.For(refused) : null;
    }

    private async Task RefuseAsync(Guid projectId, Guid featureId, string message, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await connection.ExecuteAsync(new CommandDefinition(Refuse, new { message, featureId }, cancellationToken: cancellationToken));
        }

        await events.PublishAsync(new FeatureDemoChanged(projectId, featureId));
    }

    private sealed record Claimed(Guid UserId, string Via, string Title);
}
