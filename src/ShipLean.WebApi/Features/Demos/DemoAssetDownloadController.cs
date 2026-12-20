using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// An agent's `curl -o asset-1.mp3 '<url>'`. Anonymous: the token in the query is the credential (no cookie, bearer or client header), and it is rate limited per IP.
// Every token that is not live is the same 404. The literal segment wins over DownloadsController's {token}. Audio and video answer ranges.
[AllowAnonymous]
[EnableRateLimiting(DownloadServices.RateLimit)]
[Route("api/downloads/demo-asset")]
public sealed class DemoAssetDownloadController(IDemoAssetTransfers transfers) : ApiControllerBase
{
    [HttpGet]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download([FromQuery] string? token, CancellationToken cancellationToken)
    {
        var file = await transfers.DownloadAsync(token ?? string.Empty, Request, cancellationToken);
        Response.Headers.CacheControl = "private, no-cache";
        return DemoAssetsController.Serve(Response, file, false);
    }
}
