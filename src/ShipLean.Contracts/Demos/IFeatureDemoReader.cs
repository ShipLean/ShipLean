namespace ShipLean.Contracts.Demos;

public interface IFeatureDemoReader
{
    Task<FeatureDemoDto> GetAsync(Guid featureId, CancellationToken cancellationToken = default);
}
