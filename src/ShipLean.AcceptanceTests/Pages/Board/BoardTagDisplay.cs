using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Board;

// The Display tags checkbox on a board's toolbar, and the tags the cards show.
public sealed class BoardTagDisplay(IPage page)
{
    public ILocator Checkbox => page.GetByTestId(BoardTestIds.DisplayTags);

    public ILocator CardTags => page.GetByTestId(BoardTestIds.CardTag);

    // Clicks the checkbox and waits for the choice to be stored.
    public async Task ToggleAsync()
    {
        var saved = await page.RunAndWaitForResponseAsync(
            () => Checkbox.ClickAsync(),
            r => r.Request.Method == "PUT" && r.Url.Contains("/api/me/preferences/view%3Aboard-tags"));
        saved.Ok.ShouldBeTrue();
    }

    // Opens a board as Tom, on a context of his own, and says whether it shows any tag on a card.
    public static async Task<bool> TomSeesTagsAsync(IPage page, string baseUrl, string boardUrl)
    {
        var context = await page.Context.Browser!.NewContextAsync(new BrowserNewContextOptions { BaseURL = baseUrl });
        try
        {
            var headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "teammate-context" };
            var login = await context.APIRequest.PostAsync("/api/auth/login", new APIRequestContextOptions
            {
                DataObject = new { email = TestUser.Tom.Email, password = TestUser.Tom.Password },
                Headers = headers,
            });
            login.Ok.ShouldBeTrue();
            var tom = await context.NewPageAsync();
            await tom.GotoAsync(boardUrl);
            await tom.GetByTestId(BoardTestIds.Card).First.WaitForAsync();
            return await tom.GetByTestId(BoardTestIds.CardTag).CountAsync() > 0;
        }
        finally
        {
            await context.CloseAsync();
        }
    }
}
