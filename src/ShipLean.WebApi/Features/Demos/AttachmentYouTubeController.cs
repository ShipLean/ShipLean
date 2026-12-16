using Microsoft.AspNetCore.Mvc;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// Retry on a video attachment whose send to YouTube failed (publish_video). The attachment's bytes are sent again; nothing is uploaded by the person.
[Route("api/attachments/{id:guid}/youtube")]
public sealed class AttachmentYouTubeController(IItemVideos videos, IProjectAccess access) : ApiControllerBase
{
    [HttpPost("retry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<NoContentResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        return await NoContentAfter(videos.RetryYouTubeAsync(id, cancellationToken));
    }
}
