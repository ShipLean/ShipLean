using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Demos.Feature.Runs;

// DemoRunStarter's counterpart for a Feature, over the same DemoRunSteps. The request is in feature_demo. Locks: the hidden item, then that row.
public sealed class FeatureDemoRunStarter(
    NpgsqlDataSource dataSource,
    DemoRunSteps steps,
    IAgentSessionStarter sessions,
    IFeatureDemoData featureData,
    IFeatureDemoPrompt prompt,
    IProjectEvents events,
    TimeProvider time)
{
    private const string FileName = "feature-demo.mp4";

    // Claims the item for a Feature with no row, or with a row that has waited and has no item yet.
    private const string Claim =
        """
        INSERT INTO feature_demo (feature_id, work_item_id, project_id)
        VALUES (@featureId, (SELECT id FROM work_item WHERE project_id = @projectId AND type = 'bau' ORDER BY number DESC LIMIT 1), @projectId)
        ON CONFLICT (feature_id) DO UPDATE SET work_item_id = excluded.work_item_id WHERE feature_demo.work_item_id IS NULL
        """;

    private const string WriteRequest =
        """
        UPDATE feature_demo SET requested_by = @userId, requested_via = @via, requested_at = @now, upload_expires_at = @expires, blocked_message = NULL, waits_for_analysis = false
        WHERE feature_id = @featureId
        """;

    // The Feature's demo item, made on first use and used again by every remake.
    public async Task<Guid> GetOrCreateItemAsync(Guid projectId, Guid featureId, string featureTitle, CancellationToken cancellationToken)
        => await steps.GetOrCreateItemAsync(
            projectId,
            $"{featureTitle} demo",
            "ShipLean Feature demo",
            async token =>
            {
                await using var connection = await dataSource.OpenConnectionAsync(token);
                return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                    "SELECT work_item_id FROM feature_demo WHERE feature_id = @featureId", new { featureId }, cancellationToken: token));
            },
            async (transaction, token) => await transaction.Connection!.ExecuteAsync(new CommandDefinition(
                Claim, new { featureId, projectId }, transaction, cancellationToken: token)) > 0,
            cancellationToken);

    // Starts an agent session whose prompt carries the upload link. LiveSession when another caller won or a session is live.
    public async Task<AgentStartOutcome> StartSessionAsync(DemoRunLink link, Guid featureId, string via, CancellationToken cancellationToken)
    {
        var data = await featureData.ReadAsync(featureId, cancellationToken);
        var inputs = await steps.ReadInputsAsync(link.ProjectId, link.BaseUrl, cancellationToken);
        var outcome = await sessions.StartWinnerAsync(
            link.ItemId, link.UserId, null,
            async (transaction, token) =>
            {
                var template = await steps.ResolveTemplateAsync(link, PromptKey.FeatureDemo, DemoPromptChannel.Session, token);
                var (grant, target) = await DecideAsync(transaction, link, featureId, via, data, inputs, token);
                return Render(data, target, grant, DemoPromptChannel.Session, template);
            },
            cancellationToken, AgentSessionMode.Demo);
        if (outcome.SessionId is not null)
        {
            await events.PublishAsync(new FeatureDemoChanged(link.ProjectId, featureId));
        }

        return outcome;
    }

    // No session: the instructions and the link go back to the caller. Refused while an agent session is live on the item.
    public async Task<FeatureDemoHandover> HandOverAsync(DemoRunLink link, Guid featureId, CancellationToken cancellationToken)
    {
        var data = await featureData.ReadAsync(featureId, cancellationToken);
        var inputs = await steps.ReadInputsAsync(link.ProjectId, link.BaseUrl, cancellationToken);
        var (grant, target) = await steps.HandOverAsync(
            link.ItemId, transaction => DecideAsync(transaction, link, featureId, "mcp", data, inputs, cancellationToken), cancellationToken);
        var template = await steps.ResolveTemplateAsync(link, PromptKey.FeatureDemo, DemoPromptChannel.Handover, cancellationToken);
        var instructions = Render(data, target, grant, DemoPromptChannel.Handover, template);
        await events.PublishAsync(new FeatureDemoChanged(link.ProjectId, featureId));
        return new FeatureDemoHandover(
            featureId,
            data.Feature.Key,
            grant.ItemKey,
            McpOpenUrls.WorkItem(grant.BaseUrl, data.Project.Key, grant.ItemKey),
            McpOpenUrls.FeatureDemo(grant.BaseUrl, data.Project.Key, data.Feature.Key),
            grant.UploadUrl,
            grant.ExpiresAt,
            grant.MaxVideoBytes,
            grant.Brand,
            instructions);
    }

    private string Render(FeatureDemoData data, FeatureDemoUploadTarget target, DemoRunGrant grant, DemoPromptChannel channel, ResolvedPrompt template)
        => template.WithFiles(prompt.Render(data, target, grant.Brand, channel, template.Text, grant.Assets));

    private async Task<(DemoRunGrant Grant, FeatureDemoUploadTarget Target)> DecideAsync(
        DbTransaction transaction, DemoRunLink link, Guid featureId, string via, FeatureDemoData data, DemoRunInputs inputs, CancellationToken cancellationToken)
    {
        var grant = await steps.DecideAsync(
            transaction, link, FileName, inputs,
            expiresAt => transaction.Connection!.ExecuteAsync(new CommandDefinition(
                WriteRequest, new { userId = link.UserId, via, now = time.GetUtcNow(), expires = expiresAt, featureId }, transaction, cancellationToken: cancellationToken)),
            cancellationToken);
        return (grant, new FeatureDemoUploadTarget(grant.UploadUrl, grant.ExpiresAt, grant.MaxVideoBytes, grant.ItemKey, data.Feature.Key, data.Feature.Title));
    }
}
