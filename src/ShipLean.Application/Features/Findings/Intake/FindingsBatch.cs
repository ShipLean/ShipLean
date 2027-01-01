namespace ShipLean.Application.Features.Findings.Intake;

// A batch that has passed every rule of K1. Person is still the raw id: it is hashed before anything is written.
internal sealed record FindingsBatch(string App, string Library, string Source, long Sent, IReadOnlyList<FindingsBatchEvent> Events);

// Tags is a JSON object of text values. Installation is in its one form, Agent is a cleaned name.
internal sealed record FindingsBatchEvent(
    string Name, double? Number, string Tags, long At, string Installation, string? Person, string? Outcome, int? DurationMs, string? Agent);
