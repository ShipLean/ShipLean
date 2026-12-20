using Microsoft.AspNetCore.Mvc;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Auth;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Instance;

// The models Cursor offers a connection's key, for the connection form's model picker.
// GET api/instance/agent-connections/{id}/cursor-models -> CursorModelDto[]
[InstanceAdmin]
[Route("api/instance/agent-connections/{id:guid}/cursor-models")]
public sealed class CursorModelsController(IAgentConnections connections) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CursorModelDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<IReadOnlyList<CursorModelDto>> List(Guid id, CancellationToken cancellationToken)
    {
        var connection = await connections.GetAsync(id, cancellationToken);
        if (connection is not { Type: AgentConnectionTypes.CursorCloud })
        {
            throw ApiException.NotFound("There is no such Cursor connection.");
        }
        // TODO: ask Cursor with ICursorAgentsApi.ListModelsAsync, using the connection's key, instead of this fixed list.
        return [new CursorModelDto("composer-2", "Composer 2"), new CursorModelDto("auto", "Auto")];
    }
}
