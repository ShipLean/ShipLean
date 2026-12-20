namespace ShipLean.Contracts.Rituals;

// Newest first, 20 at a time. NextBefore goes back as `before`; null on the last page.
public sealed record RitualRunsDto(IReadOnlyList<RitualRunDto> Runs, Guid? NextBefore);
