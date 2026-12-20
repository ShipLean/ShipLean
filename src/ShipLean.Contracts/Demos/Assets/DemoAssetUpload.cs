namespace ShipLean.Contracts.Demos.Assets;

public sealed record DemoAssetUpload(string FileName, string? ContentType, Stream Content);
