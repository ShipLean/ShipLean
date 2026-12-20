using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// An agent's `curl -T file '<url>'` after save_demo_asset. Anonymous: the token in the query is the credential (no cookie, bearer or client header),
// and it is rate limited per IP. The token is in the query on purpose, as for a video: the path reaches the request log, the query string does not.
[AllowAnonymous]
[EnableRateLimiting(UploadServices.RateLimit)]
[Route("api/uploads/demo-asset")]
public sealed class DemoAssetUploadController(IDemoAssetTransfers transfers) : ApiControllerBase
{
    [HttpPut]
    [StreamedUpload]
    [ProducesResponseType<DemoAssetUploadedDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DemoAssetUploadedDto> Upload([FromQuery] string? token, CancellationToken cancellationToken)
        => transfers.UploadAsync(token ?? string.Empty, Request, cancellationToken);
}
