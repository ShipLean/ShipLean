using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Fakes.Taskboard;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Views;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Taskboard;

[Route("api/projects/{projectId:guid}/no-feature-board")]
public sealed class NoFeatureBoardReadController(FakeNoFeatureBoard board) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<NoFeatureBoardViewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoFeatureBoardViewDto> Get(Guid projectId, CancellationToken cancellationToken)
        => board.GetAsync(projectId, cancellationToken);
}
