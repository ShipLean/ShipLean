namespace ShipLean.Application.Features.Demos.Upload;

// The upload's optional image: image/png or image/jpeg, decided by its bytes.
public sealed record DemoThumbnail(string ContentType, ReadOnlyMemory<byte> Content);
