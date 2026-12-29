using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.AgentDispatch.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Auth;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.AgentDispatch;

// The Runs panel of the instance admin's Agents tab.
// GET api/instance/agent-runs        -> AgentRunsDto (50 a page, filtered)
// GET api/instance/agent-runs/{id}   -> AgentSessionDto (also needs membership of the run's project)
[InstanceAdmin]
[Route("api/instance/agent-runs")]
public sealed class AgentRunsController(AgentRuns runs) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<AgentRunsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    public Task<AgentRunsDto> List([FromQuery] AgentRunsFilter filter, CancellationToken cancellationToken) => runs.ListAsync(filter, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AgentSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<AgentSessionDto> Get(Guid id, CancellationToken cancellationToken) => runs.GetAsync(id, cancellationToken);
}
