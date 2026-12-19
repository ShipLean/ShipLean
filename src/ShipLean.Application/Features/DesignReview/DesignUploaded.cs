using ShipLean.Contracts.Attachments;

namespace ShipLean.Application.Features.DesignReview;

// What a design upload stored: the new version, and the project and user the controller counts design_review.version_returned for.
public sealed record DesignUploaded(AttachmentDto Attachment, Guid ProjectId, Guid UserId);
