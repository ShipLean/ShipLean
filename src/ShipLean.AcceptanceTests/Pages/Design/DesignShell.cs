using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Design;

// The Design shell: the side menu item, the two pages and the turned-off message. Wave-1 page objects each own a part of the pages.
public sealed class DesignShell(IPage page)
{
    public ILocator MenuItem => page.GetByTestId(DesignTestIds.MenuItem);

    public ILocator NavOverview => page.GetByTestId(DesignTestIds.NavOverview);

    public ILocator NavTokens => page.GetByTestId(DesignTestIds.NavTokens);

    public ILocator OverviewPage => page.GetByTestId(DesignTestIds.OverviewPage);

    public ILocator TokensPage => page.GetByTestId(DesignTestIds.TokensPage);

    public ILocator NavMockups => page.GetByTestId(DesignTestIds.NavMockups);

    public ILocator MockupsPage => page.GetByTestId(DesignTestIds.MockupsPage);

    public ILocator MockupPage => page.GetByTestId(DesignTestIds.MockupPage);

    public ILocator DesignOff => page.GetByTestId(DesignTestIds.DesignOff);

    public static string OverviewPath(string projectKey) => $"/p/{projectKey}/design";

    public static string TokensPath(string projectKey) => $"/p/{projectKey}/design/tokens";

    public static string MockupsPath(string projectKey) => $"/p/{projectKey}/design/mockups";

    public static string MockupPath(string projectKey, string itemKey) => $"/p/{projectKey}/design/mockups/{itemKey}";
}
