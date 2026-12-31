using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Feature.YouTube;

// TODO: a stand-in until a Feature demo's video goes to YouTube: there is never a failed send to retry.
public sealed class FeatureDemoYouTubeRetry : IFeatureDemoYouTubeRetry
{
    public Task<FeatureDemoDto> RetryAsync(Guid featureId, CancellationToken cancellationToken = default)
        => Task.FromException<FeatureDemoDto>(ApiException.Conflict("This demo has no failed YouTube upload to retry."));
}
