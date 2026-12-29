using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.ProjectSettings;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.ProjectSettings;

[Route("api/projects/{id:guid}/estimate-switch")]
public sealed class EstimateSwitchController(ProjectSettingsService settings, IProjectAccess access) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<EstimateSwitchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<EstimateSwitchDto> Get(Guid id, CancellationToken cancellationToken)
    {
        await access.RequireAsync(id, ProjectRole.Admin, cancellationToken);
        return await settings.EstimateSwitchAsync(id, cancellationToken);
    }
}
