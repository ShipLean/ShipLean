using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Rituals.Views;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Rituals;

// The runs of a ritual: the list, one run, and an admin's seen, reply and stop.
[Route("api")]
public sealed class RitualRunsController(IRitualViews views) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/rituals/{ritualId:guid}/runs")]
    [ProducesResponseType<RitualRunsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualRunsDto> List(Guid projectId, Guid ritualId, [FromQuery] Guid? before, CancellationToken cancellationToken)
        => views.RunsAsync(projectId, ritualId, before, cancellationToken);

    [HttpGet("projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}")]
    [ProducesResponseType<RitualRunDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualRunDetailDto> Get(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => views.RunAsync(projectId, ritualId, runId, cancellationToken);

    [HttpPost("projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/seen")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> Seen(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => NoContentAfter(views.SeenAsync(projectId, ritualId, runId, cancellationToken));

    [HttpPost("projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/reply")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<NoContentResult> Reply(Guid projectId, Guid ritualId, Guid runId, RitualReplyDto body, CancellationToken cancellationToken)
        => NoContentAfter(views.ReplyAsync(projectId, ritualId, runId, body.Text, cancellationToken));

    [HttpPost("projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/stop")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<NoContentResult> Stop(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => NoContentAfter(views.StopAsync(projectId, ritualId, runId, cancellationToken));
}
