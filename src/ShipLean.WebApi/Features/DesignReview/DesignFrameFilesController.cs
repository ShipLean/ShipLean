using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.DesignReview.Frames;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

// A design's review iframe and its sibling files. Anonymous: the token in the URL is the credential (the sandboxed frame sends no cookie), and it is rate
// limited per IP. AntiFramingStartupFilter puts the review policy on every response under /api/design-frames/, errors included.
[AllowAnonymous]
[EnableRateLimiting(DesignFrameServices.RateLimit)]
[Route("api/design-frames/{token}/{name}")]
public sealed class DesignFrameFilesController(DesignFrameFiles handler) : ApiControllerBase
{
    [HttpGet]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Serve(string token, string name, CancellationToken cancellationToken)
    {
        var (attachment, content) = await handler.OpenAsync(token, name, Request, cancellationToken);
        return new DesignFrameResult(content.Content, content.ContentType, attachment.Name);
    }
}
