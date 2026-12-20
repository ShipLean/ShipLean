using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// A project's demo assets. There is no list route: the list comes with GET demo-settings, so the screen makes one request. Each write answers the whole list.
[Route("api/projects/{id:guid}/demo-assets")]
public sealed class DemoAssetsController(IDemoAssetForms forms, IDemoAssetWrites writes, IDemoAssets assets, IDemoAssetFiles files, IProjectAccess access) : ApiControllerBase
{
    // The file arrives as multipart form data: name, kind, whenToUse, source, then file last. The action binds no form.
    [HttpPost]
    [StreamedUpload]
    [ProducesResponseType<DemoAssetsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<DemoAssetsDto> Add(Guid id, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Admin, cancellationToken);
        await forms.AddAsync(id, Request, cancellationToken);
        return await assets.ListAsync(id, cancellationToken);
    }

    // The same form; without a file part the file stays.
    [HttpPut("{assetId:guid}")]
    [StreamedUpload]
    [ProducesResponseType<DemoAssetsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<DemoAssetsDto> Edit(Guid id, Guid assetId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Admin, cancellationToken);
        await forms.EditAsync(id, assetId, Request, cancellationToken);
        return await assets.ListAsync(id, cancellationToken);
    }

    [HttpDelete("{assetId:guid}")]
    [ProducesResponseType<DemoAssetsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<DemoAssetsDto> Remove(Guid id, Guid assetId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Admin, cancellationToken);
        await writes.RemoveAsync(id, assetId, cancellationToken);
        return await assets.ListAsync(id, cancellationToken);
    }

    [HttpPost("{assetId:guid}/restore")]
    [ProducesResponseType<DemoAssetsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<DemoAssetsDto> Restore(Guid id, Guid assetId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Admin, cancellationToken);
        await writes.RestoreAsync(id, assetId, cancellationToken);
        return await assets.ListAsync(id, cancellationToken);
    }

    // The current file, for the page's player and previews. ?v= is the file's id from ContentUrl: the current one may be kept for a year (private), anything else is revalidated.
    // Audio and video are served with ranges so a player can skip through them.
    [HttpGet("{assetId:guid}/content")]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Content(Guid id, Guid assetId, [FromQuery] string? v, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Member, cancellationToken);
        var file = await files.OpenAsync(id, assetId, cancellationToken);
        Response.Headers.CacheControl = v == file.AttachmentId.ToString("N") ? "private, max-age=31536000, immutable" : "private, no-cache";
        return Serve(Response, file, file.Inline);
    }

    // Shared with the link route: the stored type, no sniffing, the sandbox policy, same-origin only, and ranges for audio and video (AttachmentFileResult).
    public static FileStreamResult Serve(HttpResponse response, DemoAssetContent file, bool inline)
    {
        response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        return new AttachmentFileResult(file.Content, file.ContentType, file.FileName, inline, file.AttachmentId)
        {
            EnableRangeProcessing = true,
            EntityTag = new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{file.AttachmentId:N}\""),
        };
    }
}
