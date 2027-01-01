namespace ShipLean.Contracts.Findings;

// One batch a library sends to POST /v1/findings (K1). Every member is nullable: IFindingsIntake checks the rules.
public sealed record FindingsBatchDto(string? App, string? Library, string? Person, long? Sent, IReadOnlyList<FindingsEventDto?>? Events);
