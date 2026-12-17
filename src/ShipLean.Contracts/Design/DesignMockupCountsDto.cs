namespace ShipLean.Contracts.Design;

// How many Features Design › Mock-ups lists, in all and under each label.
public sealed record DesignMockupCountsDto(int All, int Proposed, int InProgress, int Shipped, int Dropped);
