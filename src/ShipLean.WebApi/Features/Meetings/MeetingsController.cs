using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Meetings;

[Route("api")]
public sealed class MeetingsController(MeetingEndpoints endpoints) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/meetings")]
    [ProducesResponseType<MeetingListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<MeetingListDto> List(
        Guid projectId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] string? attendee, [FromQuery] bool unlinked, [FromQuery] string? words,
        [FromQuery] string? externalId, CancellationToken cancellationToken)
        => endpoints.ListAsync(projectId, new MeetingFilter(from, to, attendee, unlinked, words, externalId), cancellationToken);

    [HttpPost("projects/{projectId:guid}/meetings")]
    [ProducesResponseType<AddMeetingResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<AddMeetingResultDto> Add(Guid projectId, AddMeetingRequest request, CancellationToken cancellationToken)
        => endpoints.AddAsync(projectId, request, cancellationToken);

    [HttpGet("meetings/{key}")]
    [ProducesResponseType<MeetingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<MeetingDto> Get(string key, CancellationToken cancellationToken, [FromQuery] bool includeTranscript = false)
        => endpoints.GetAsync(key, includeTranscript, cancellationToken);

    [HttpPatch("meetings/{key}")]
    [ProducesResponseType<MeetingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<MeetingDto> Update(string key, UpdateMeetingRequest request, CancellationToken cancellationToken)
        => endpoints.UpdateAsync(key, request, cancellationToken);
}
