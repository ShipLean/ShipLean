using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Feature.Runs;

// The Create demo button and the hand-over to an agent. Who may ask is FeatureDemoEligibility's; who gets the upload link is FeatureDemoRunStarter's.
public sealed class FeatureDemoRuns(
    NpgsqlDataSource dataSource,
    IProjectAccess access,
    ISprintsGate sprints,
    FeatureDemoRunStarter starter,
    IAgentSessionStarter sessions,
    IFeatureDemoReader reader,
    ICurrentUser currentUser,
    IFeatureDemoGate gate,
    IProjectEvents events,
    IUsageEvents usage,
    TimeProvider time) : IFeatureDemoRuns
{
    private const string Read =
        $"""
        SELECT w.project_id AS projectId, w.title, s.category = 'completed' AS completed, EXISTS (
            SELECT 1 FROM feature_demo d JOIN agent_session a ON a.work_item_id = d.work_item_id
            WHERE d.feature_id = w.id AND a.mode <> 'design' AND a.state IN {AgentSessionLiveStates.Sql}) AS liveSession
        FROM work_item w JOIN state s ON s.id = w.state_id
        WHERE w.id = @featureId AND w.type = 'feature'
        """;

    // A button's request with no analysis: nothing but the request is written, so the old video and link stay.
    private const string Hold =
        """
        INSERT INTO feature_demo (feature_id, project_id, requested_by, requested_via, requested_at, waits_for_analysis, blocked_message)
        VALUES (@featureId, @projectId, @userId, 'button', @now, true, @message)
        ON CONFLICT (feature_id) DO UPDATE SET requested_by = excluded.requested_by, requested_via = excluded.requested_via,
            requested_at = excluded.requested_at, waits_for_analysis = true, blocked_message = excluded.blocked_message
        """;

    // Writes only when the demo wasn't waiting, so two presses at once count one hold.
    private const string StartWaiting = Hold + " WHERE NOT feature_demo.waits_for_analysis";

    public async Task<FeatureDemoDto> CreateFromButtonAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        var feature = await RequireFeatureAsync(featureId, cancellationToken);
        var baseUrl = await BaseUrlAsync(cancellationToken);
        var facts = new FeatureDemoEligibilityFacts(
            await sprints.IsEnabledAsync(feature.ProjectId, cancellationToken),
            feature.Completed,
            feature.LiveSession,
            await sessions.PlanProjectAsync(feature.ProjectId, null, cancellationToken),
            !string.IsNullOrWhiteSpace(baseUrl),
            false);
        if (FeatureDemoEligibility.ForButton(facts) is { } refused)
        {
            throw refused;
        }

        if (!await gate.IsReadyAsync(featureId, cancellationToken))
        {
            await HoldAsync(feature.ProjectId, featureId, cancellationToken);
            return await reader.GetAsync(featureId, cancellationToken);
        }

        var itemId = await starter.GetOrCreateItemAsync(feature.ProjectId, featureId, feature.Title, cancellationToken);
        var link = new DemoRunLink(feature.ProjectId, itemId, currentUser.Id, null, "ShipLean", baseUrl!.TrimEnd('/'));
        var outcome = await starter.StartSessionAsync(link, featureId, "button", cancellationToken);
        return outcome.Block switch
        {
            null => await reader.GetAsync(featureId, cancellationToken),
            AgentStartBlock.LiveSession => throw ApiException.Conflict(FeatureDemoEligibility.LiveSessionMessage),
            { } block => throw ApiException.Validation(AgentStartMessages.For(block)),
        };
    }

    // It starts no agent, and it refuses a Feature with no retro analysis, because the caller would make the video now.
    public async Task<FeatureDemoHandover> CreateForAgentAsync(
        Guid featureId, string baseUrl, string agentStamp, Guid? authorizationId, CancellationToken cancellationToken = default)
    {
        var feature = await RequireFeatureAsync(featureId, cancellationToken);
        var facts = new FeatureDemoEligibilityFacts(
            await sprints.IsEnabledAsync(feature.ProjectId, cancellationToken),
            feature.Completed,
            feature.LiveSession,
            null,
            !string.IsNullOrWhiteSpace(baseUrl),
            await gate.IsReadyAsync(featureId, cancellationToken));
        if (FeatureDemoEligibility.ForAgent(facts) is { } refused)
        {
            throw refused;
        }

        var itemId = await starter.GetOrCreateItemAsync(feature.ProjectId, featureId, feature.Title, cancellationToken);
        var link = new DemoRunLink(feature.ProjectId, itemId, currentUser.Id, authorizationId, agentStamp, baseUrl);
        return await starter.HandOverAsync(link, featureId, cancellationToken);
    }

    // The flag is set before the second check, so an analysis saved in between is not missed: its writer finds the flag, or this does, and
    // only one of them wins the release's claim.
    private async Task HoldAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken)
    {
        bool waited;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var request = new { featureId, projectId, userId = currentUser.Id, now = time.GetUtcNow(), message = FeatureDemoGate.WaitingMessage };
            waited = await connection.ExecuteAsync(new CommandDefinition(StartWaiting, request, cancellationToken: cancellationToken)) == 0;
            if (waited)
            {
                await connection.ExecuteAsync(new CommandDefinition(Hold, request, cancellationToken: cancellationToken));
            }
        }

        if (!waited)
        {
            usage.Track(new UsageEvent(
                UsageEventNames.FeatureDemoHeldForAnalysis, UsageSurface.System, UsageActor.System, projectId, 1, UsageOutcome.Ok,
                null, null, $"system:{nameof(FeatureDemoGate)}", time.GetUtcNow(), new Dictionary<string, object>()));
        }

        // The flag is committed: an aborted request must not leave a demo that nothing releases.
        await events.PublishAsync(new FeatureDemoChanged(projectId, featureId));
        if (await gate.IsReadyAsync(featureId, CancellationToken.None))
        {
            await gate.ReleaseAsync(projectId, featureId, CancellationToken.None);
        }
    }

    private async Task<FeatureFacts> RequireFeatureAsync(Guid featureId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var feature = await connection.QuerySingleOrDefaultAsync<FeatureFacts>(new CommandDefinition(Read, new { featureId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Feature not found.");
        await access.RequireAsync(feature.ProjectId, ProjectRole.Member, cancellationToken);
        return feature;
    }

    private async Task<string?> BaseUrlAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition("SELECT base_url FROM instance_settings", cancellationToken: cancellationToken));
    }

    private sealed record FeatureFacts(Guid ProjectId, string Title, bool Completed, bool LiveSession);
}
