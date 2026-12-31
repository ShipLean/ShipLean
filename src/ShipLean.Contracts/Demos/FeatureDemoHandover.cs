namespace ShipLean.Contracts.Demos;

// What an agent that films a Feature's demo itself is given (SprintDemoHandover's counterpart).
// PageUrl is absolute: the agent is outside the web app. In FeatureDemoLinkDto and FeatureDemoListRowDto it is a path.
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
