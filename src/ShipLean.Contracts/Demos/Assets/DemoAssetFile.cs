namespace ShipLean.Contracts.Demos.Assets;

// What links are made from. AttachmentId is the exact file.
public sealed record DemoAssetFile(
    Guid AssetId,
    Guid AttachmentId,
    string Name,
    DemoAssetKind Kind,
    string? WhenToUse,
    string? Source,
    string FileName,
    string ContentType,
    long SizeBytes);
