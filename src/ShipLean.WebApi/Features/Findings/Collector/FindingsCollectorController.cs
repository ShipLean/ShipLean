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
[Route(FindingsCollectorPipeline.Path)]
[EnableRateLimiting(FindingsCollectorServices.RateLimit)]
public sealed class FindingsCollectorController(IFindingsIntake intake, TimeProvider clock) : ApiControllerBase
{
    private const string NotABatch = "The body is not a findings batch.";

    // As long as a library waits for its answer (K2), so a body still arriving then has no one to tell.
    public static TimeSpan BodyPatience { get; } = TimeSpan.FromSeconds(10);

    // The body is read by hand: a browser sends it as text/plain, so that it never causes a preflight. StreamedUpload keeps
    // MVC from reading it first when a sender calls it a form.
    [HttpPost]
    [StreamedUpload]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status408RequestTimeout)]
    [ProducesResponseType<ApiError>(StatusCodes.Status413PayloadTooLarge)]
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

    private async Task<FindingsBatchDto> ReadBatchAsync(CancellationToken cancellationToken)
    {
        using var patience = new CancellationTokenSource(BodyPatience, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, patience.Token);
        try
        {
            // One byte more than a batch may have, to see that there is one.
            var body = new byte[FindingsCollectorPipeline.LargestBody + 1];
            var length = await Request.Body.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, either.Token);
            if (length > FindingsCollectorPipeline.LargestBody)
            {
                throw new BadHttpRequestException("The body is too large.", StatusCodes.Status413PayloadTooLarge);
            }

            using var json = new MemoryStream(body, 0, length, writable: false);
            return await JsonSerializer.DeserializeAsync<FindingsBatchDto>(json, JsonSerializerOptions.Web, either.Token)
                ?? throw ApiException.Validation(NotABatch);
        }
        catch (JsonException)
        {
            throw ApiException.Validation(NotABatch);
        }
        catch (OperationCanceledException) when (patience.IsCancellationRequested)
        {
            throw new BadHttpRequestException("The body took too long to arrive.", StatusCodes.Status408RequestTimeout);
        }
    }

    private string? Header(string name) => Request.Headers.TryGetValue(name, out var value) ? value.ToString() : null;
}
