using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Design;

public static class MockupLabels
{
    public static MockupLabel Of(StateCategory category) => category switch
    {
        StateCategory.Proposed => MockupLabel.Proposed,
        StateCategory.InProgress or StateCategory.Resolved => MockupLabel.InProgress,
        StateCategory.Completed => MockupLabel.Shipped,
        StateCategory.Removed => MockupLabel.Dropped,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };
}
