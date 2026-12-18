using System.Text.RegularExpressions;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Design;

// What the Overview and Tokens pages share and show: the source bar, the card when there is no system, the checks and the colour roles.
public sealed class DesignSystemPages(IPage page)
{
    public ILocator SourceName => page.GetByTestId(DesignTestIds.SourceName);

    public ILocator TierPill => page.GetByTestId(DesignTestIds.TierPill);

    public ILocator StateCard => page.GetByTestId(DesignTestIds.StateCard);

    public ILocator StateTitle => page.GetByTestId(DesignTestIds.StateTitle);

    public ILocator ReadNow => page.GetByTestId(DesignTestIds.ReadNow);

    public ILocator OpenSettings => page.GetByTestId(DesignTestIds.OpenSettings);

    public ILocator OverviewBody => page.GetByTestId(DesignTestIds.OverviewBody);

    public ILocator TokensBody => page.GetByTestId(DesignTestIds.TokensBody);

    public ILocator RoleRows => page.GetByTestId(DesignTestIds.RoleRow);

    public ILocator FailingCheck => page.GetByTestId(DesignTestIds.CheckRow).Filter(new() { Has = page.GetByTestId(DesignTestIds.CheckResult).Filter(new() { HasTextRegex = new Regex("Fail\\s*$") }) });

    public ILocator TierButton(string tierId) => page.GetByTestId(DesignTestIds.TierButton).Filter(new() { HasTextRegex = new Regex($"^{tierId}") });

    public ILocator AddToBacklog => page.GetByTestId(DesignTestIds.AddToBacklog);

    public ILocator StoryLink => page.GetByTestId(DesignTestIds.StoryLink);
}
