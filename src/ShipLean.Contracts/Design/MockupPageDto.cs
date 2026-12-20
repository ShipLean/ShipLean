using ShipLean.Contracts.DesignReview;

namespace ShipLean.Contracts.Design;

// A marked HTML page on a Feature: a screen mock-up, a design, or both. Design is true for a design to review; OpenComments is its open design comments.
// ScreenMockup is the screen mock-up mark. Version and ToAnswer are set only for a design: its version (as the review page shows it) and the asks not yet settled.
public sealed record MockupPageDto(
    Guid Id, string Name, long SizeBytes, bool Design = false, int OpenComments = 0, bool ScreenMockup = true, DesignVersionDto? Version = null, int ToAnswer = 0);
