namespace ShipLean.Contracts.Demos;

// The assets a sprint demo prompt lists, voices first. NotListed counts those that did not fit and got no link. ExpiresAt is when the links stop working.
public sealed record DemoPromptAssets(IReadOnlyList<DemoPromptAsset> Assets, int NotListed, DateTimeOffset ExpiresAt);
