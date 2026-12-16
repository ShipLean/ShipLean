namespace ShipLean.Application.Fakes.YouTube;

// The thumbnail the fake holds for a video: its type and bytes.
public sealed record FakeYouTubeThumbnail(string ContentType, ReadOnlyMemory<byte> Content);
