namespace ShipLean.Contracts.Attachments;

// Message is the sentence to show beside the file ("" when the outcome needs none).
// Design is true when the file it replaces is a design and design review is on; NextVersion is then the version the new file becomes.
public sealed record AttachmentCheckOutcomeDto(string Name, AttachmentOutcome Outcome, string Message, bool Design = false, int? NextVersion = null);
