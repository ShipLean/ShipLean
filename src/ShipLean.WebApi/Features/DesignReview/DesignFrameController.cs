using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview.Frames;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

// POST .../design/reviews/{itemKey}/frame: a design's review frame. The open is counted here (SelfEmitted) once the token exists, unless the page says
// reopen=true: it re-mints for a new version or an expired token, which is not a new open.
[Route("api")]
public sealed class DesignFrameController(DesignFrames frames, ICurrentUser currentUser, IUsageEvents events, IUsageScope scope, TimeProvider time) : ApiControllerBase
{
    [HttpPost("projects/{projectId:guid}/design/reviews/{itemKey}/frame")]
    [ProducesResponseType<MockupFrameDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<MockupFrameDto> Open(Guid projectId, string itemKey, [FromQuery] string name, [FromQuery] bool reopen, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        var frame = await frames.OpenAsync(projectId, itemKey, name, cancellationToken);
        if (!reopen)
        {
            SelfEmittedUsage.TrackOk(
                events, scope, time, started, UsageEventNames.DesignReviewOpened, currentUser.Id, "api:DesignFrame.Open", projectId, surface: UsageSurfaces.Of(User));
        }

        return frame;
    }
}
