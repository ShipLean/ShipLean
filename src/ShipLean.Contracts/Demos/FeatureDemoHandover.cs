namespace ShipLean.Contracts.Demos;

// What an agent that films a Feature's demo itself is given (SprintDemoHandover's counterpart).
public sealed record FeatureDemoHandover(
    Guid FeatureId,
    string FeatureKey,
    string ItemKey,
    string ItemUrl,
    string PageUrl,
    string UploadUrl,
    DateTimeOffset UploadExpiresAt,
    long MaxVideoBytes,
    DemoBrand Brand,
    string Instructions);
