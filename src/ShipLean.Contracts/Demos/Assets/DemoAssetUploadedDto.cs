namespace ShipLean.Contracts.Demos.Assets;

public sealed record DemoAssetUploadedDto(string Name, DemoAssetKind Kind, string FileName, long SizeBytes, bool Replaced);
