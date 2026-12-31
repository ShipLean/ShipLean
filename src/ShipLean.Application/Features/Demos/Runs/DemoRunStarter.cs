using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Demos.Runs;

// K6. What a Feature's run shares is in DemoRunSteps. The sprint data and the brand's blob work are read before any transaction and take no lock. The decision (DecideAsync) runs on the winner's
// transaction only: the sprint's requested fields, the revoke of the old links, the new link, the brand's logo link, the assets' links and the prompt. No sprint row
// lock is held across IWorkItemStore, and IWorkItemStore is never called inside a decision.
public sealed class DemoRunStarter(
    NpgsqlDataSource dataSource,
    IWorkItemStore workItems,
    IAgentSessionStarter sessions,
    ISprintDemoData sprintData,
    ISprintDemoPrompt prompt,
    IPromptResolver prompts,
    DemoPromptFileSettings fileSettings,
    IDemoBrandSource brandSource,
    DemoAssetPromptSource assetSource,
    ITransferTokens transfers,
    IProjectEvents events,
    AttachmentLimits limits,
    TimeProvider time) : IDemoRunStarter
{
    private readonly DemoRunSteps _steps = new(dataSource, workItems, prompts, fileSettings, brandSource, assetSource, transfers, limits);

    public async Task<Guid> GetOrCreateItemAsync(Guid projectId, Guid sprintId, string sprintName, CancellationToken cancellationToken)
        => await _steps.GetOrCreateItemAsync(
            projectId,
            $"{sprintName} demo",
            "ShipLean sprint demo",
            async token =>
            {
                await using var connection = await dataSource.OpenConnectionAsync(token);
                return await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    "SELECT demo_work_item_id FROM sprint WHERE id = @sprintId", new { sprintId }, cancellationToken: token));
            },
            (transaction, token) => ClaimItemAsync(transaction, projectId, sprintId, token),
            cancellationToken);

    public async Task<AgentStartOutcome> StartSessionAsync(DemoRunRequest request, CancellationToken cancellationToken)
    {
        var data = await sprintData.ReadAsync(request.SprintId, cancellationToken);
        var inputs = await _steps.ReadInputsAsync(request.ProjectId, request.BaseUrl, cancellationToken);
        var outcome = await sessions.StartWinnerAsync(
            request.ItemId, request.UserId, null,
            async (transaction, token) =>
            {
                // After the starter's guards, so a blocked start records no serving. The serving is on its own connection.
                var template = await _steps.ResolveTemplateAsync(LinkOf(request), PromptKey.SprintDemo, DemoPromptChannel.Session, token);
                return (await DecideAsync(transaction, request, data, inputs, token)).Finish(prompt, data, DemoPromptChannel.Session, template).Instructions;
            },
            cancellationToken, AgentSessionMode.Demo);
        if (outcome.SessionId is not null)
        {
            await events.PublishAsync(new SprintDemoChanged(request.ProjectId, request.SprintId));
        }

        return outcome;
    }

    public async Task<SprintDemoHandover> HandOverAsync(DemoRunRequest request, CancellationToken cancellationToken)
    {
        var data = await sprintData.ReadAsync(request.SprintId, cancellationToken);
        var inputs = await _steps.ReadInputsAsync(request.ProjectId, request.BaseUrl, cancellationToken);
        var decision = await _steps.HandOverAsync(
            request.ItemId, transaction => DecideAsync(transaction, request, data, inputs, cancellationToken), cancellationToken);
        // Nothing is stored with the handover's text, so it is resolved after the commit: a demo that rolls back leaves no serving behind.
        var template = await _steps.ResolveTemplateAsync(LinkOf(request), PromptKey.SprintDemo, DemoPromptChannel.Handover, cancellationToken);
        var decided = decision.Finish(prompt, data, DemoPromptChannel.Handover, template);
        await events.PublishAsync(new SprintDemoChanged(request.ProjectId, request.SprintId));
        return decided;
    }

    private static DemoRunLink LinkOf(DemoRunRequest request)
        => new(request.ProjectId, request.ItemId, request.UserId, request.AuthorizationId, request.AgentStamp, request.BaseUrl);

    private static async Task<bool> ClaimItemAsync(DbTransaction transaction, Guid projectId, Guid sprintId, CancellationToken cancellationToken)
    {
        var claimed = await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sprint SET demo_work_item_id = (SELECT id FROM work_item WHERE project_id = @projectId AND type = 'bau' ORDER BY number DESC LIMIT 1)
            WHERE id = @sprintId AND demo_work_item_id IS NULL
            """,
            new { projectId, sprintId }, transaction, cancellationToken: cancellationToken));
        return claimed > 0;
    }

    private async Task<Decision> DecideAsync(
        DbTransaction transaction, DemoRunRequest request, SprintDemoData data, DemoRunInputs inputs, CancellationToken cancellationToken)
    {
        var grant = await _steps.DecideAsync(
            transaction, LinkOf(request), "sprint-demo.mp4", inputs,
            expiresAt => transaction.Connection!.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sprint SET demo_requested_by = @userId, demo_requested_via = @via, demo_requested_at = @now, demo_blocked_message = NULL, demo_upload_expires_at = @expires, demo_waits_for_analysis = false
                WHERE id = @sprintId
                """,
                new { userId = request.UserId, via = request.Via, now = time.GetUtcNow(), expires = expiresAt, sprintId = request.SprintId }, transaction, cancellationToken: cancellationToken)),
            cancellationToken);
        var target = new DemoUploadTarget(grant.UploadUrl, grant.ExpiresAt, grant.MaxVideoBytes, grant.ItemKey, data.Sprint.Name);
        return new Decision(
            new SprintDemoHandover(
                request.SprintId,
                grant.ItemKey,
                McpOpenUrls.WorkItem(grant.BaseUrl, data.Project.Key, grant.ItemKey),
                McpOpenUrls.SprintDemo(grant.BaseUrl, data.Project.Key, request.SprintId),
                grant.UploadUrl,
                grant.ExpiresAt,
                grant.MaxVideoBytes,
                grant.Brand,
                string.Empty),
            target,
            grant.Assets);
    }

    // The writes' result: everything but the rendered instructions, which need the resolved prompt.
    private sealed record Decision(SprintDemoHandover Handover, DemoUploadTarget Target, DemoPromptAssets? Assets)
    {
        public SprintDemoHandover Finish(ISprintDemoPrompt prompt, SprintDemoData data, DemoPromptChannel channel, ResolvedPrompt template)
            => Handover with { Instructions = template.WithFiles(prompt.Render(data, Target, Handover.Brand, channel, template.Text, Assets)) };
    }
}
