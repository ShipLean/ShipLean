using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Taskboard.TaskBoards;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Views;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Taskboard;

[Route("api/projects/{projectId:guid}/task-boards")]
public sealed class TaskBoardsController(TaskBoardViews boards) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<TaskBoardsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<TaskBoardsDto> Get(Guid projectId, CancellationToken cancellationToken)
        => boards.GetAsync(projectId, cancellationToken);
}
