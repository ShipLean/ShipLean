namespace ShipLean.Contracts.Demos.Assets;

// Ordered by kind as DemoAssetKind lists them, then by name.
public sealed record DemoAssetsDto(long MaxBytes, IReadOnlyList<DemoAssetDto> Assets);
