namespace ShipLean.Contracts.Demos.Assets;

// What an upload link will save. AssetId null: a new asset.
public sealed record DemoAssetDraft(Guid? AssetId, DemoAssetFields Fields);
