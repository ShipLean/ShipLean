namespace ShipLean.Contracts.WorkItems.Estimates;

// The sum of a group of items. Total: the shown estimate of the stories, bugs or cards in the group, added up. Left: what is still
// open of them, added up. Unestimated: how many items in the group have no estimate.
public sealed record TokenTotalDto(long Total, long Left, int Unestimated);
