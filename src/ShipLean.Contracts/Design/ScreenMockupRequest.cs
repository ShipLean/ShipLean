namespace ShipLean.Contracts.Design;

// The body of POST /api/attachments/{id}/screen-mockup: true marks the file as a screen mock-up, false clears the mark.
public sealed record ScreenMockupRequest(bool ScreenMockup);
