namespace ShipLean.Contracts.Videos;

// FileName is the attachment the upload becomes. UploadUrl carries the token: never log it or write it anywhere a person can read it. The thumbnail fields are
// set only when a thumbnail was asked for; its link expires with the video's.
public sealed record ItemVideoUploadLink(
    Guid VideoId,
    string FileName,
    string UploadUrl,
    DateTimeOffset ExpiresAt,
    long MaxVideoBytes,
    string? ThumbnailUploadUrl = null,
    long? MaxThumbnailBytes = null);
