using System.Text.Json;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

// The seeded Storefront project, switched to tokens through its settings page, with items of the journey's own.
public abstract class EstimateJourney : SeededAcceptanceTest
{
    private static readonly Dictionary<string, string> Headers = new() { ["X-ShipLean-Client"] = "estimate-journey" };

    protected Task SwitchToTokensAsync() => SwitchAsync(SettingsTestIds.EstimateTokens);

    // Picks the unit on the Sprints settings tab, saves and answers the question. `beforeConfirm` reads the open dialog.
    protected async Task SwitchAsync(string unitOption, Func<Task>? beforeConfirm = null)
    {
        await Page.GotoAsync(Links.ProjectSettings("SHIP", "sprints"));
        await Page.GetByTestId(unitOption).CheckAsync();
        await Page.GetByTestId(SettingsTestIds.Save).ClickAsync();
        var confirm = Page.GetByTestId(SettingsTestIds.UnitDialogConfirm);
        await Expect(confirm).ToBeEnabledAsync();
        if (beforeConfirm is not null)
        {
            await beforeConfirm();
        }

        var saved = await Page.RunAndWaitForApiAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/settings", "PUT", () => confirm.ClickAsync());
        saved.Ok.ShouldBeTrue(await saved.TextAsync());
        await Expect(confirm).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(unitOption)).ToBeCheckedAsync();
    }

    protected async Task<Item> CreateAsync(string type, string title, Item? parent = null, Guid? sprintId = null)
    {
        var response = await Page.Context.APIRequest.PostAsync("/api/work-items", new APIRequestContextOptions
        {
            Headers = Headers,
            DataObject = new { projectId = SeedIds.Projects.Ship, type, title, parentId = parent?.Id, sprintId },
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        var json = JsonDocument.Parse(await response.TextAsync()).RootElement;
        return new Item(json.GetProperty("id").GetGuid(), json.GetProperty("key").GetString()!, title);
    }

    // Writes fields of an item against the revision just read, such as new { estimateTokens = new { value = 60000 } }.
    protected async Task ChangeAsync(Item item, object changes)
    {
        var read = await Page.Context.APIRequest.GetAsync($"/api/work-items/{item.Id}");
        read.Ok.ShouldBeTrue(await read.TextAsync());
        var revision = JsonDocument.Parse(await read.TextAsync()).RootElement.GetProperty("revision").GetInt32();
        var response = await Page.Context.APIRequest.PatchAsync($"/api/work-items/{item.Id}", new APIRequestContextOptions
        {
            Headers = Headers,
            DataObject = new { expectedRevision = revision, changes },
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
    }

    protected Task EstimateAsync(Item item, long tokens) =>
        ChangeAsync(item, new { estimateTokens = new { value = tokens } });

    // The parts of the estimate mark drawn inside a row, card or cell.
    protected static ILocator Own(ILocator within) => within.GetByTestId(EstimateTestIds.Own);

    protected static ILocator Sum(ILocator within) => within.GetByTestId(EstimateTestIds.Sum);

    protected sealed record Item(Guid Id, string Key, string Title);
}
