using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Findings.Collector;

// The collector the two packages send to (K1, K2): POST /v1/findings, outside /api like the OAuth routes. Anonymous.
[AllowAnonymous]
[Route("v1/findings")]
[EnableRateLimiting(FindingsCollectorServices.RateLimit)]
public sealed class FindingsCollectorController(IFindingsIntake intake) : ApiControllerBase
{
    private const string NotABatch = "The body is not a findings batch.";

    // The body is read by hand: a browser sends it as text/plain, so that it never causes a preflight. StreamedUpload keeps
    // MVC from reading it first when a sender calls it a form.
    [HttpPost]
    [StreamedUpload]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        var batch = await ReadBatchAsync(cancellationToken);
        var sender = new FindingsSender(Header(HeaderNames.Origin), Header(HeaderNames.UserAgent), Header(HeaderNames.AcceptLanguage));
        return await intake.StoreAsync(batch, sender, cancellationToken) switch
        {
            FindingsIntakeResult.Stored => NoContent(),
            FindingsIntakeResult.UnknownApp => throw ApiException.NotFound("No project collects findings for this app name."),
            FindingsIntakeResult.TooMany => throw ApiException.RateLimited("Too many findings for this project. Try again later."),
            _ => throw new UnreachableException(),
        };
    }

    // Without this, a GET would reach the single-page app's fallback.
    [HttpGet, HttpHead, HttpPut, HttpPatch, HttpDelete, HttpOptions]
    [ProducesResponseType(StatusCodes.Status405MethodNotAllowed)]
    public IActionResult Refuse()
    {
        Response.Headers.Allow = HttpMethods.Post;
        return StatusCode(StatusCodes.Status405MethodNotAllowed);
    }

    private async Task<FindingsBatchDto> ReadBatchAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<FindingsBatchDto>(Request.Body, JsonSerializerOptions.Web, cancellationToken)
                ?? throw ApiException.Validation(NotABatch);
        }
        catch (JsonException)
        {
            throw ApiException.Validation(NotABatch);
        }
    }

    private string? Header(string name) => Request.Headers.TryGetValue(name, out var value) ? value.ToString() : null;
}
