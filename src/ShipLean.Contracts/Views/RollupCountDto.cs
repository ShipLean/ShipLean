using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Reads.Tree;

namespace ShipLean.Contracts.Views;

// Descendants of one type under a card or row. Closed = Completed category; every other live state is open. InCurrentSprint
// and InOtherSprint are the open ones planned into the current sprint or another sprint (WorkTreeRollupDto says which is which).
// InProgress is the open ones that are started. TODO: always 0 until the progress bars work counts it.
public sealed record RollupCountDto(WorkItemTypeId Type, int Open, int Closed, int InCurrentSprint, int InOtherSprint, int InProgress = 0)
{
    public static RollupCountDto From(WorkTreeRollupDto rollup) =>
        new(rollup.Type, rollup.Open, rollup.Closed, rollup.OpenInCurrentSprint, rollup.OpenInOtherSprint, rollup.InProgress);
}
