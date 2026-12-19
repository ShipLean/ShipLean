namespace ShipLean.Contracts.DesignReview;

// The design's current version. Version counts the rows with that name on the item, archived ones included, oldest first (v1 is the first upload);
// Versions is how many there are. UploadedBy is null for an import with no user.
public sealed record DesignVersionDto(string Name, Guid AttachmentId, int Version, int Versions, string UploadedLabel, string? UploadedBy);
