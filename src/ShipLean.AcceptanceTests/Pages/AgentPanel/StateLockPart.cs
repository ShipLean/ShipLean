using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.AgentPanel;

// What shows a locked state inside one part of a page: a board card, or the item's form in the page or the modal.
public sealed class StateLockPart(ILocator root)
{
    public ILocator Chip => root.GetByTestId(ComponentTestIds.StateLockChip);

    public ILocator Icon => root.GetByTestId(ComponentTestIds.StateLockIcon);

    public ILocator Bar => root.GetByTestId(ComponentTestIds.StateLockBar);
}
