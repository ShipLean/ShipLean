using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Design.Frames;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Design;

[Route("api")]
public sealed class MockupFrameController(MockupFrames frames) : ApiControllerBase
{
    [HttpPost("projects/{projectId:guid}/design/mockups/{itemKey}/frame")]
    [ProducesResponseType<MockupFrameDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<MockupFrameDto> Open(Guid projectId, string itemKey, CancellationToken cancellationToken)
        => frames.OpenAsync(projectId, itemKey, cancellationToken);
}
