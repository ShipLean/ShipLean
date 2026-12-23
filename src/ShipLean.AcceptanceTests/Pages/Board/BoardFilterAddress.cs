namespace ShipLean.AcceptanceTests.Pages.Board;

// The board opened by a link that carries its filter, and the page's address while a filter is on.
public sealed class BoardFilterAddress(IPage page)
{
    public async Task OpenAsync(string projectKey, string level, string query) =>
        await page.GotoAsync($"{Harness.Links.Board(projectKey, level)}{query}");

    public async Task ReloadAsync() => await page.ReloadAsync();
}
