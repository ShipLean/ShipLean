using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Rituals.Admin;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Application.Features.Rituals.Views;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Rituals;

// Rituals: prompts a project runs on an agent on a schedule. Every route checks project access, then the role, then the gate (rituals_disabled, 403).
[Route("api")]
public sealed class RitualsController(IRitualViews views, IRitualAdmin admin, IRitualRunNow runNow) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/rituals")]
    [ProducesResponseType<RitualListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualListDto> List(Guid projectId, CancellationToken cancellationToken) => views.ListAsync(projectId, cancellationToken);

    [HttpGet("projects/{projectId:guid}/rituals/mark")]
    [ProducesResponseType<RitualMarkDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualMarkDto> Mark(Guid projectId, CancellationToken cancellationToken) => views.MarkAsync(projectId, cancellationToken);

    [HttpGet("projects/{projectId:guid}/rituals/form")]
    [ProducesResponseType<RitualFormDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualFormDto> Form(Guid projectId, [FromQuery] Guid? ritualId, CancellationToken cancellationToken)
        => admin.FormAsync(projectId, ritualId, cancellationToken);

    [HttpPost("projects/{projectId:guid}/rituals/schedule-preview")]
    [ProducesResponseType<RitualSchedulePreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualSchedulePreviewDto> SchedulePreview(Guid projectId, RitualSchedulePreviewRequestDto body, CancellationToken cancellationToken)
        => admin.PreviewAsync(projectId, body.Schedule, cancellationToken);

    [HttpPost("projects/{projectId:guid}/rituals")]
    [ProducesResponseType<RitualCreatedDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualCreatedDto> Create(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
        => admin.CreateAsync(projectId, body, cancellationToken);

    [HttpGet("projects/{projectId:guid}/rituals/{ritualId:guid}")]
    [ProducesResponseType<RitualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<RitualDto> Get(Guid projectId, Guid ritualId, CancellationToken cancellationToken) => views.GetAsync(projectId, ritualId, cancellationToken);

    [HttpPut("projects/{projectId:guid}/rituals/{ritualId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> Update(Guid projectId, Guid ritualId, RitualPutDto body, CancellationToken cancellationToken)
        => NoContentAfter(admin.UpdateAsync(projectId, ritualId, body, cancellationToken));

    [HttpPut("projects/{projectId:guid}/rituals/{ritualId:guid}/enabled")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> SetEnabled(Guid projectId, Guid ritualId, RitualEnabledPutDto body, CancellationToken cancellationToken)
        => NoContentAfter(admin.SetEnabledAsync(projectId, ritualId, body.Enabled, cancellationToken));

    [HttpPost("projects/{projectId:guid}/rituals/{ritualId:guid}/run-now")]
    [ProducesResponseType<RitualRunNowDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiError>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiError>(StatusCodes.Status429TooManyRequests)]
    public Task<RitualRunNowDto> RunNow(Guid projectId, Guid ritualId, CancellationToken cancellationToken) => runNow.RunAsync(projectId, ritualId, cancellationToken);
}
