using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Data;

// TODO: fixed data in the final shape, whatever the Feature; replace it with the database reads.
public sealed class FeatureDemoDataReader : IFeatureDemoData
{
    public Task<FeatureDemoData> ReadAsync(Guid featureId, CancellationToken cancellationToken = default)
        => Task.FromResult(new FeatureDemoData(
            new FeatureDemoFeature("SHIP-1", "A finished Feature", "/p/SHIP/items/SHIP-1", new DateOnly(2026, 1, 1)),
            new SprintDemoProject("SHIP", "ShipLean", null, null, string.Empty),
            [new SprintDemoFeatureData("SHIP-1", "A finished Feature", "Done", "/p/SHIP/items/SHIP-1", string.Empty, null, null, [], null, new([], [], [], []), [], [])],
            new SprintDemoRetroData([], [], [], []),
            [],
            new FeatureDemoDelaySummary(0, 0, 0, 0),
            [],
            false));
}
