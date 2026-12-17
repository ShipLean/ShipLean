using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Design;

// The Screen mock-ups group of the Feature's attachments rail and its ▣ toggles.
public sealed class FeatureRailMockups(IPage page)
{
    private ILocator Rail => page.GetByTestId(FeatureTestIds.AttachmentsRail);

    public ILocator Group => Rail.GetByTestId(FeatureTestIds.RailGroupMockup);

    public ILocator Images => Rail.GetByTestId(FeatureTestIds.RailGroupImage);

    public ILocator Hint => Rail.GetByTestId(FeatureTestIds.RailMockupHint);

    public ILocator ToggleOf(ILocator scope, string name) =>
        scope.GetByTestId(FeatureTestIds.RailItem).Filter(new LocatorFilterOptions { HasText = name }).GetByTestId(FeatureTestIds.RailItemMockupToggle);
}
