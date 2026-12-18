using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Design;

[Route("api")]
public sealed class DesignSystemController(DesignSystemEndpoints endpoints) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/design/system")]
    [ProducesResponseType<DesignSystemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignSystemDto> Get(Guid projectId, CancellationToken cancellationToken)
        => endpoints.GetAsync(projectId, cancellationToken);

    [HttpPost("projects/{projectId:guid}/design/system/read")]
    [ProducesResponseType<DesignSystemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignSystemDto> Read(Guid projectId, CancellationToken cancellationToken)
        => endpoints.ReadAsync(projectId, cancellationToken);

    [HttpPost("projects/{projectId:guid}/design/system/checks/{checkId}/story")]
    [ProducesResponseType<DesignCheckStoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<DesignCheckStoryDto> AddStory(Guid projectId, string checkId, CancellationToken cancellationToken)
        => endpoints.AddStoryAsync(projectId, checkId, cancellationToken);
}
