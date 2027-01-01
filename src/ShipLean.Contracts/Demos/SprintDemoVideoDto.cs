namespace ShipLean.Contracts.Demos;

// PosterUrl is the thumbnail that came with the video; null when none did.
public sealed record SprintDemoVideoDto(
    Guid AttachmentId, string ContentUrl, string Name, long SizeBytes, decimal DurationSeconds, string DurationLabel, string DeliveredLabel, string? PosterUrl);
