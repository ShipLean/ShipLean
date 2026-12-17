using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.Design.Frames;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Design;

// A mock-up page's iframe and its sibling files. Anonymous: the token in the URL is the credential (the sandboxed frame sends no cookie),
// and it is rate limited per IP. AntiFramingStartupFilter puts the sandbox headers on every response under /api/mockups/.
[AllowAnonymous]
[EnableRateLimiting(MockupServices.RateLimit)]
[Route("api/mockups/{token}/{name}")]
public sealed class MockupFilesController(MockupFrameFiles handler) : ApiControllerBase
{
    [HttpGet]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Serve(string token, string name, CancellationToken cancellationToken)
    {
        var (attachment, content) = await handler.OpenAsync(token, name, Request, cancellationToken);
        return new MockupFileResult(content.Content, content.ContentType, attachment.Name);
    }
}
