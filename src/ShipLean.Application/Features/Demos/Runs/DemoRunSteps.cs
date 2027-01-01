using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Demos.Runs;

// What a sprint's run and a Feature's share: the hidden BAU item, and the winner's decision (revoke the old links, issue the new one, write the request,
// prepare the brand and the assets). What differs between them (where the request is written, the data and the prompt) is the caller's.
public sealed class DemoRunSteps(
    NpgsqlDataSource dataSource,
    IWorkItemStore workItems,
    IPromptResolver prompts,
    DemoPromptFileSettings fileSettings,
    IDemoBrandSource brandSource,
    DemoAssetPromptSource assetSource,
    ITransferTokens transfers,
    AttachmentLimits limits)
{
    public const string LiveSessionMessage = "An agent session is already making this demo.";

    private static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(24);

    // existing reads the item already claimed. claim runs as the create's last step, under the project lock, where the new item is the project's
    // highest-numbered BAU item; false means another caller claimed first, so the create rolls back and theirs is read.
    public async Task<Guid> GetOrCreateItemAsync(
        Guid projectId,
        string title,
        string madeBy,
        Func<CancellationToken, Task<Guid?>> existing,
        Func<DbTransaction, CancellationToken, Task<bool>> claim,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            if (await existing(cancellationToken) is { } id)
            {
                return id;
            }

            try
            {
                // Webhook origin is the write with no acting person: the history says ShipLean made it, and it works off a request.
                var written = await workItems.CreateAsync(
                    new WorkItemCreate(projectId, WorkItemTypeId.Bau, title, null, null, null),
                    WriteOptions.FromWebhook(madeBy, async (transaction, token) =>
                    {
                        if (!await claim(transaction, token))
                        {
                            throw new DemoItemTakenException();
                        }
                    }),
                    cancellationToken);
                return written.Written!.Id;
            }
            catch (DemoItemTakenException)
            {
                // Read the winner's.
            }
        }
    }

    public async Task<DemoRunInputs> ReadInputsAsync(Guid projectId, string baseUrl, CancellationToken cancellationToken)
    {
        var inspection = await brandSource.InspectAsync(projectId, cancellationToken);
        return new DemoRunInputs(inspection, await assetSource.ChooseAsync(projectId, baseUrl, cancellationToken));
    }

    // The winner's writes, all on the transaction. The old links are revoked before the new one is issued; writeRequest comes after the
    // link so the request carries the link's own expiry.
    public async Task<DemoRunGrant> DecideAsync(
        DbTransaction transaction,
        DemoRunLink link,
        string fileName,
        DemoRunInputs inputs,
        Func<DateTimeOffset, Task> writeRequest,
        CancellationToken cancellationToken)
    {
        await transfers.RevokeAsync(TransferKind.Demo, link.ItemId, transaction, cancellationToken);
        await transfers.RevokeAsync(TransferKind.DemoLogo, link.ItemId, transaction, cancellationToken);
        var issued = await transfers.IssueAsync(
            new NewTransfer(TransferKind.Demo, link.ItemId, null, fileName, "video/mp4", link.UserId, link.AuthorizationId, link.AgentStamp, LinkLifetime),
            transaction, cancellationToken);
        await writeRequest(issued.ExpiresAt);
        var brand = await brandSource.PrepareAsync(
            inputs.Inspection, link.ProjectId, link.ItemId, link.UserId, link.AuthorizationId, link.AgentStamp, link.BaseUrl, transaction, cancellationToken);
        var assets = await assetSource.LinkAsync(
            inputs.Assets, link.ProjectId, link.UserId, link.AuthorizationId, link.AgentStamp, link.BaseUrl, transaction, cancellationToken);
        var itemKey = await transaction.Connection!.ExecuteScalarAsync<string>(new CommandDefinition(
            "SELECT key FROM work_item WHERE id = @itemId", new { itemId = link.ItemId }, transaction, cancellationToken: cancellationToken)) ?? string.Empty;
        var baseUrl = link.BaseUrl.TrimEnd('/');
        var uploadUrl = $"{baseUrl}/api/uploads/demo?token={Uri.EscapeDataString(issued.Token)}";
        return new DemoRunGrant(itemKey, baseUrl, uploadUrl, issued.ExpiresAt, limits.MaxDemoBytes, brand, assets);
    }

    // A hand-over: no session. The item is locked, a live session refuses, and decide runs in the same transaction.
    public async Task<T> HandOverAsync<T>(Guid itemId, Func<DbTransaction, Task<T>> decide, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @itemId FOR NO KEY UPDATE", new { itemId }, transaction, cancellationToken: cancellationToken));
        var live = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            $"SELECT EXISTS (SELECT 1 FROM agent_session WHERE work_item_id = @itemId AND mode <> 'design' AND state IN {AgentSessionLiveStates.Sql})",
            new { itemId }, transaction, cancellationToken: cancellationToken));
        if (live)
        {
            throw ApiException.Conflict(LiveSessionMessage);
        }

        var decided = await decide(transaction);
        await transaction.CommitAsync(cancellationToken);
        return decided;
    }

    // The prompt is resolved before any transaction (the serving is recorded on its own connection), so a demo that rolls back never leaves a
    // serving row behind that was recorded inside it.
    public async Task<ResolvedPrompt> ResolveTemplateAsync(DemoRunLink link, PromptKey prompt, DemoPromptChannel channel, CancellationToken cancellationToken)
    {
        string itemKey;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            itemKey = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT key FROM work_item WHERE id = @itemId", new { itemId = link.ItemId }, cancellationToken: cancellationToken)) ?? string.Empty;
        }

        // A relay session has no OAuth client (D16), so it is addressed as another agent; a handover goes to the caller. A relay session can
        // open a file only when the setting says its host gives it the tool; the agent taking a handover is connected, so it can.
        var session = channel == DemoPromptChannel.Session;
        return await prompts.ResolveAsync(
            new PromptRequest(link.ProjectId, prompt, session ? PromptAgents.Other : null, itemKey, link.UserId, InlineFiles: session && !fileSettings.UseTool),
            cancellationToken);
    }
}
