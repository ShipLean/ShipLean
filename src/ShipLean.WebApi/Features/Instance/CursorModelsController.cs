using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Auth;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Instance;

// The models Cursor offers a connection's key, for the connection form's model picker.
// GET api/instance/agent-connections/{id}/cursor-models -> CursorModelDto[]; 404 for an unknown, archived or non-Cursor connection.
[InstanceAdmin]
[Route("api/instance/agent-connections/{id:guid}/cursor-models")]
public sealed class CursorModelsController(CursorModelLister models) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CursorModelDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CursorModelDto>> List(Guid id, CancellationToken cancellationToken) => models.ListAsync(id, cancellationToken);
}
