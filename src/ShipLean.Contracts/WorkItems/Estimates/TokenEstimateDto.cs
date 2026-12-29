namespace ShipLean.Contracts.WorkItems.Estimates;

// Own: the item's own estimate. ChildSum: what the items under it add up to; null when nothing under it has an estimate.
// What shows is Own, else ChildSum, else "not estimated". Left: what is still open of it. Unestimated: how many items under it
// have no estimate and nothing under them (0 on an item with no children). SumOver: Own is set and ChildSum is more than 25% over it.
public sealed record TokenEstimateDto(long? Own, long? ChildSum, long Left, int Unestimated, bool SumOver);
