using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.WorkItemDetails.Attachments;

[Route("api/attachments/{id:guid}")]
public sealed class AttachmentsController(AttachmentEndpoints endpoints, ICurrentRequest request, ICurrentUser currentUser, IUsageEvents events, IUsageScope scope, TimeProvider time) : ApiControllerBase
{
    [HttpGet("content")]
    [Produces("application/octet-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        var (attachment, content, inline) = await endpoints.DownloadAsync(id, cancellationToken);
        // A media element always sends ranges, so a stream counts nothing here; the video page's open is counted by AttachmentVideo.View.
        if (request.Header(HeaderNames.Range) is null)
        {
            SelfEmittedUsage.TrackOk(
                events, scope, time, started, UsageEventNames.AttachmentViewed, currentUser.Id, "api:Attachments.Download", scope.ProjectId,
                new Dictionary<string, object> { [UsageProps.AttachmentKind] = KindName(attachment.Kind) },
                UsageSurfaces.Of(User));
        }

        return new AttachmentFileResult(content.Content, content.ContentType, attachment.Name, inline, attachment.Id);
    }

    private static string KindName(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Markdown => "markdown",
        AttachmentKind.Image => "image",
        AttachmentKind.Video => "video",
        _ => "file",
    };

    [HttpPost("archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> Archive(Guid id, CancellationToken cancellationToken)
        => NoContentAfter(endpoints.ArchiveAsync(id, cancellationToken));
}
