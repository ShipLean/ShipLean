namespace ShipLean.Contracts.Videos;

// FileName is the attachment the upload becomes. UploadUrl carries the token: never log it or write it anywhere a person can read it.
public sealed record ItemVideoUploadLink(Guid VideoId, string FileName, string UploadUrl, DateTimeOffset ExpiresAt, long MaxVideoBytes);
