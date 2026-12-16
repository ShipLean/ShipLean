namespace ShipLean.Contracts.Videos;

// What PUT api/uploads/video (and its thumbnail) answers. ToYouTube is false when the project had no connected channel when the file landed, so it stays only on the item.
public sealed record ItemVideoUploadedDto(string Key, Guid AttachmentId, string Name, long SizeBytes, bool ToYouTube, string OpenUrl);
