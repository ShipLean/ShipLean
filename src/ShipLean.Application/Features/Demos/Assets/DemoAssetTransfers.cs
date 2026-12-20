using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Assets;

// What the two anonymous link routes do. The request acts as the token's user, and the role is taken now, not when the link was made: a removed member, an admin who
// became a member, an unknown, expired or spent token, and a file that was removed or replaced all answer the same 404 for their route, with the same body.
// A download can be repeated until the link expires. An upload is claimed before its body is read, so of two concurrent PUTs only one saves, and it is given back
// when the save did not happen. A save that may have committed is never given back, so a link cannot save twice.
public sealed class DemoAssetTransfers(
    IProjectTransferTokens links, ITransferTokens tokens, IProjectAccess access, IDemoAssets assets, IDemoAssetFiles files, IDemoAssetWrites writes,
    AttachmentLimits limits, IUsageEvents events, TimeProvider clock) : IDemoAssetTransfers
{
    private const string Via = "save_demo_asset";

    private const string BadDownload = "That download link is not valid.";

    private const string BadUpload = "That upload link is not valid.";

    private const string DownloadSource = "api:DemoAssetDownload.Download";

    public async Task<DemoAssetContent> DownloadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
    {
        var started = clock.GetTimestamp();
        var grant = await links.FindAsync(ProjectTransferKind.DemoAsset, token, cancellationToken) ?? throw ApiException.NotFound(BadDownload);
        var attachmentId = grant.AttachmentId ?? throw ApiException.NotFound(BadDownload);
        ActAs(request, grant.UserId);
        await RequireRoleAsync(grant.ProjectId, ProjectRole.Member, BadDownload, cancellationToken);
        var file = (await assets.FilesAsync(grant.ProjectId, null, cancellationToken)).FirstOrDefault(f => f.AttachmentId == attachmentId)
            ?? throw ApiException.NotFound(BadDownload);
        DemoAssetContent content;
        try
        {
            content = await files.OpenExactAsync(grant.ProjectId, attachmentId, cancellationToken);
        }
        catch (ApiException error) when (error.Code == ApiErrorCodes.NotFound)
        {
            throw ApiException.NotFound(BadDownload);
        }

        // A media element and a resumed download send ranges, so a ranged request counts nothing.
        if (!request.Headers.ContainsKey(HeaderNames.Range))
        {
            events.Track(new UsageEvent(
                UsageEventNames.ProjectDemoAssetDownloaded, UsageSurface.Mcp, UsageActor.ForUser(grant.UserId), grant.ProjectId, 1, UsageOutcome.Ok, null,
                (long)clock.GetElapsedTime(started).TotalMilliseconds, DownloadSource, clock.GetUtcNow(),
                new Dictionary<string, object> { [UsageProps.AssetKind] = JsonNamingPolicy.CamelCase.ConvertName(file.Kind.ToString()) }));
        }

        return content;
    }

    public async Task<DemoAssetUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
    {
        var grant = await links.FindAsync(ProjectTransferKind.DemoAssetUpload, token, cancellationToken) ?? throw ApiException.NotFound(BadUpload);
        var draft = grant.Draft ?? throw ApiException.NotFound(BadUpload);
        ActAs(request, grant.UserId);
        await RequireRoleAsync(grant.ProjectId, ProjectRole.Admin, BadUpload, cancellationToken);
        // An edit is for an asset that is still there, whatever length is declared. What it left out is taken from the asset as it is now.
        var live = draft.AssetId is { } assetToEdit
            ? (await assets.FilesAsync(grant.ProjectId, null, cancellationToken)).FirstOrDefault(f => f.AssetId == assetToEdit) ?? throw ApiException.NotFound(BadUpload)
            : null;
        if (request.ContentLength > limits.MaxBytes)
        {
            throw TooLarge();
        }

        // Claimed before the body is read, so of two concurrent PUTs only one saves.
        if (!await tokens.ClaimAsync(token, cancellationToken))
        {
            throw ApiException.NotFound(BadUpload);
        }

        var saved = false;
        try
        {
            // The store counts the bytes and refuses the one past the limit, so Kestrel's own cap (30 MB by default) is lifted.
            if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } cap)
            {
                cap.MaxRequestBodySize = null;
            }

            var assetId = await SaveAsync(grant, draft, Merged(draft, live), request.Body, cancellationToken);
            saved = true;
            return await UploadedAsync(grant.ProjectId, assetId, draft);
        }
        catch (ApiException error) when (error.Code == ApiErrorCodes.NotFound)
        {
            await GiveBackAsync(token, saved, error);
            throw ApiException.NotFound(BadUpload);
        }
        catch (Exception error)
        {
            await GiveBackAsync(token, saved, error);
            throw;
        }
    }

    // The fields an edit left out come from the live asset, so an upload never undoes a change made since the link was made.
    private static DemoAssetFields Merged(DemoAssetDraft draft, DemoAssetFile? live)
    {
        var fields = draft.Fields;
        if (live is null)
        {
            return fields;
        }

        var left = draft.LeftOut;
        var name = left.HasFlag(DemoAssetDraft.Left.Name) ? live.Name : fields.Name;
        var kind = left.HasFlag(DemoAssetDraft.Left.Kind) ? live.Kind : fields.Kind;
        var whenToUse = left.HasFlag(DemoAssetDraft.Left.WhenToUse) ? live.WhenToUse : fields.WhenToUse;
        var source = left.HasFlag(DemoAssetDraft.Left.Source) ? live.Source : fields.Source;
        return new DemoAssetFields(name, kind, whenToUse, source);
    }

    private async Task<Guid> SaveAsync(ProjectTransferGrant grant, DemoAssetDraft draft, DemoAssetFields fields, Stream body, CancellationToken cancellationToken)
    {
        var upload = new DemoAssetUpload(grant.Name, grant.ContentType, body);
        var source = new AttachmentSource(grant.AgentStamp, Via);
        if (draft.AssetId is not { } assetId)
        {
            return await writes.AddAsync(grant.ProjectId, fields, upload, source, cancellationToken);
        }

        await writes.EditAsync(grant.ProjectId, assetId, fields, upload, source, cancellationToken);
        return assetId;
    }

    private async Task<DemoAssetUploadedDto> UploadedAsync(Guid projectId, Guid assetId, DemoAssetDraft draft)
    {
        // The save has happened: nothing here may give the link back.
        var file = (await assets.FilesAsync(projectId, null, CancellationToken.None)).FirstOrDefault(f => f.AssetId == assetId)
            ?? throw ApiException.Conflict("The asset was removed as it was saved.");
        return new DemoAssetUploadedDto(file.Name, file.Kind, file.FileName, file.SizeBytes, draft.AssetId is not null);
    }

    // When the link is given back for a retry. The save returned: it is spent, whatever fails afterwards. The save threw a DbException: its commit may have gone through,
    // so it stays spent and the agent asks for a new link. Anything else (a refusal, a cancelled request, a body that broke off, a blob store that failed) happened before the
    // commit, which DemoAssetWrites does last and with no cancellation: give it back. If giving it back fails, the first failure is still the answer.
    private async Task GiveBackAsync(string token, bool saved, Exception error)
    {
        if (saved || error is DbException)
        {
            return;
        }

        try
        {
            await tokens.ReleaseAsync(token, CancellationToken.None);
        }
        catch (DbException)
        {
            // The first failure is the answer.
        }
    }

    private async Task RequireRoleAsync(Guid projectId, ProjectRole role, string message, CancellationToken cancellationToken)
    {
        try
        {
            await access.RequireAsync(projectId, role, cancellationToken);
        }
        catch (ApiException error) when (error.Code is ApiErrorCodes.NotFound or ApiErrorCodes.Forbidden)
        {
            throw ApiException.NotFound(message);
        }
    }

    private ApiException TooLarge()
        => ApiException.Validation($"An asset can be at most {limits.MaxBytes / (1024 * 1024)} MB.", "file");

    // The request acts as the token's user from here on (ICurrentUser reads the principal).
    private static void ActAs(HttpRequest request, Guid userId)
        => request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "demo-asset-token"));
}
