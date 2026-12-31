namespace ShipLean.Contracts.Demos;

public interface IFeatureDemoYouTubeRetry
{
    Task<FeatureDemoDto> RetryAsync(Guid featureId, CancellationToken cancellationToken = default);
}
