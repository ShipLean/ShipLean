namespace ShipLean.Contracts.Demos;

public interface IFeatureDemoData
{
    Task<FeatureDemoData> ReadAsync(Guid featureId, CancellationToken cancellationToken = default);
}
