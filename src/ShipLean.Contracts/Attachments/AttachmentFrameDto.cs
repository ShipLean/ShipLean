using ShipLean.Contracts.Design;

namespace ShipLean.Contracts.Attachments;

// An HTML attachment for its page: the file, its work item, and the mock-up frame it renders in (Frame.BaseUrl plus the file's name).
public sealed record AttachmentFrameDto(AttachmentDto Attachment, MarkdownWorkItemDto WorkItem, MockupFrameDto Frame);
