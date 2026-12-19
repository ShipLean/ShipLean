using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

// An agent's `curl -T file '<url>'` of the next version of a design. Anonymous: the token in the query is the credential (no cookie, bearer or client header),
// and it is rate limited per IP. The token is in the query on purpose: the path reaches the request log, the query string does not.
[AllowAnonymous]
[EnableRateLimiting(UploadServices.RateLimit)]
[Route("api/uploads/design")]
public sealed class DesignUploadController(DesignUploads uploads, IUsageEvents events, IUsageScope scope, TimeProvider time) : ApiControllerBase
{
    [HttpPut]
    [StreamedUpload]
    [ProducesResponseType<AttachmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<AttachmentDto> Upload([FromQuery] string? token, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        var uploaded = await uploads.UploadAsync(token ?? string.Empty, Request, cancellationToken);
        SelfEmittedUsage.TrackOk(events, scope, time, started, UsageEventNames.DesignReviewVersionReturned, uploaded.UserId, "api:DesignUpload.Upload", uploaded.ProjectId);
        return uploaded.Attachment;
    }
}
