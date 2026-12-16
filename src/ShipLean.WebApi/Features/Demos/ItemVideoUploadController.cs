using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.Demos.Videos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// An agent's `curl -T video.mp4 '<url>'` after publish_video. Anonymous: the token in the query is the credential (no cookie, bearer or client header),
// and it is rate limited per IP. The token is in the query on purpose, as for a demo: the path reaches the request log, the query string does not.
[AllowAnonymous]
[EnableRateLimiting(UploadServices.RateLimit)]
[Route("api/uploads/video")]
public sealed class ItemVideoUploadController(IItemVideoUploads uploads) : ApiControllerBase
{
    [HttpPut]
    [StreamedUpload]
    [ProducesResponseType<ItemVideoUploadedDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<ItemVideoUploadedDto> Upload([FromQuery] string? token, CancellationToken cancellationToken)
        => uploads.UploadAsync(token ?? string.Empty, Request, cancellationToken);

    // The thumbnail publish_video asked for (thumbnail true): a PNG or JPEG of at most 2 MB, on its own one-use link.
    [HttpPut("thumbnail")]
    [ProducesResponseType<ItemVideoUploadedDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<ItemVideoUploadedDto> UploadThumbnail([FromQuery] string? token, CancellationToken cancellationToken)
        => uploads.UploadThumbnailAsync(token ?? string.Empty, Request, cancellationToken);
}
