namespace ShipLean.Contracts.Demos.Assets;

// The wire shape. AddedLabel is about the current file; ContentUrl carries the file's id as ?v=.
public sealed record DemoAssetDto(
    Guid Id,
    string Name,
    DemoAssetKind Kind,
    string? WhenToUse,
    string? Source,
    string FileName,
    string ContentType,
    long SizeBytes,
    string AddedLabel,
    DemoAssetPreview Preview,
    string ContentUrl);
