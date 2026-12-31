using Microsoft.AspNetCore.Mvc;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Demos;

// Reads answer whatever the project's sprints setting is. features.RequireAsync checks membership before anything else.
[Route("api/projects/{projectId:guid}/work-items/by-key/{itemKey}/demo")]
public sealed class FeatureDemoController(
    IFeatureDemoKeys features, IFeatureDemoReader reader, IFeatureDemoRuns runs, IFeatureDemoYouTubeRetry youTube) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<FeatureDemoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<FeatureDemoDto> Get(Guid projectId, string itemKey, CancellationToken cancellationToken)
        => await reader.GetAsync(await features.RequireAsync(projectId, itemKey, cancellationToken), cancellationToken);

    [HttpPost]
    [ProducesResponseType<FeatureDemoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<FeatureDemoDto> Create(Guid projectId, string itemKey, CancellationToken cancellationToken)
        => await runs.CreateFromButtonAsync(await features.RequireAsync(projectId, itemKey, cancellationToken), cancellationToken);

    [HttpPost("youtube/retry")]
    [ProducesResponseType<FeatureDemoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public async Task<FeatureDemoDto> RetryYouTube(Guid projectId, string itemKey, CancellationToken cancellationToken)
        => await youTube.RetryAsync(await features.RequireAsync(projectId, itemKey, cancellationToken), cancellationToken);
}
