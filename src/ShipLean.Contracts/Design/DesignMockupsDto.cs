namespace ShipLean.Contracts.Design;

// Design › Mock-ups: the Features ordered by label (Proposed, In progress, Shipped, Dropped), then newest marked file first, and the counts.
public sealed record DesignMockupsDto(IReadOnlyList<DesignMockupFeatureDto> Features, DesignMockupCountsDto Counts);
