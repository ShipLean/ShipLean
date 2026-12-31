using Microsoft.AspNetCore.Mvc;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Sprints;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Sprints.Crud;

[Route("api/sprints/{id:guid}")]
public sealed class SprintsController(ISprintStore store, IProjectAccess access, ISprintsGate sprints) : ApiControllerBase
{
    [HttpPatch]
    [ProducesResponseType<SprintDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<SprintDto> Update(Guid id, SprintUpdate update, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.Sprint, id, ProjectRole.Member, cancellationToken);
        await sprints.RequireEnabledAsync(projectId, cancellationToken);
        return await store.UpdateAsync(id, update, cancellationToken);
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.Sprint, id, ProjectRole.Member, cancellationToken);
        await sprints.RequireEnabledAsync(projectId, cancellationToken);
        return await NoContentAfter(store.DeleteAsync(id, cancellationToken));
    }
}
