namespace ShipLean.Contracts.Demos.Assets;

// The caller disposes Content.
public sealed record DemoAssetContent(Guid AttachmentId, string FileName, string ContentType, Stream Content, bool Inline);
