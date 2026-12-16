using ShipLean.Contracts.WorkItems;

namespace ShipLean.Contracts.Attachments;

// A video attachment for its page: the file, its work item, and the item's other live videos, oldest first, without this one.
public sealed record AttachmentVideoDto(AttachmentDto Attachment, MarkdownWorkItemDto WorkItem, IReadOnlyList<AttachmentDto> OtherVideos);
