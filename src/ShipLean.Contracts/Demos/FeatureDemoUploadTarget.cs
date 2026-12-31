namespace ShipLean.Contracts.Demos;

// Where the video goes. ItemKey is the hidden item the upload is recorded on.
public sealed record FeatureDemoUploadTarget(string Url, DateTimeOffset ExpiresAt, long MaxVideoBytes, string ItemKey, string FeatureKey, string FeatureTitle);
