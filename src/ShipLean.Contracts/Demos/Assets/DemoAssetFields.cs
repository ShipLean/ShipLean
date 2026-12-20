namespace ShipLean.Contracts.Demos.Assets;

public sealed record DemoAssetFields(string Name, DemoAssetKind Kind, string? WhenToUse, string? Source);
