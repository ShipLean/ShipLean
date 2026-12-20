using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Demos;
using ShipLean.Contracts;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Demos;

// A project's Assets panel on the real page, over the real store: an admin adds a sound, plays it, changes its note and file, removes it and brings it back; a member plays
// and downloads one but is offered no way to change it. The admin works in SHIP, whose panel starts empty; the member's test has MOB (Joel its admin, Priya a member) so that neither depends on the order the tests run in.
[TestFixture]
public class DemoAssetsJourneyTests : SeededAcceptanceTest
{
    private static readonly Dictionary<string, string> ClientHeaders = new() { [ClientHeader.Name] = "acceptance-test" };

    private static readonly string AssetsRoute = $"/api/projects/{SeedIds.Projects.Ship}/demo-assets";

    private async Task<JsonElement> AssetOnServerAsync(string name)
    {
        var response = await Page.Context.APIRequest.GetAsync($"/api/projects/{SeedIds.Projects.Ship}/demo-settings", new APIRequestContextOptions { Headers = ClientHeaders });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        using var document = JsonDocument.Parse(await response.TextAsync());
        return document.RootElement.GetProperty("assets").GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name).Clone();
    }

    private async Task<byte[]> ContentOnServerAsync(JsonElement asset)
    {
        var response = await Page.Context.APIRequest.GetAsync(asset.GetProperty("contentUrl").GetString()!, new APIRequestContextOptions { Headers = ClientHeaders });
        response.Ok.ShouldBeTrue();
        return await response.BodyAsync();
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task AdminAddsEditsRemovesAndRestoresAnAsset_WhenReloaded_ShouldStillHaveIt()
    {
        const string name = "Journey admin bed";
        var assets = new DemoAssetsPanel(Page);
        var firstFile = DemoAssetsPanel.Wav(30);
        var secondFile = DemoAssetsPanel.Wav(31);
        await assets.GotoAsync("SHIP");
        await Expect(assets.AssetsEmpty).ToBeVisibleAsync();

        // Add a short sound with a note.
        await assets.AssetsAdd.ClickAsync();
        await Expect(assets.AssetDialog).ToBeVisibleAsync();
        await assets.ChooseFileAsync("journey-bed.wav", "audio/wav", firstFile);
        await assets.AssetName.FillAsync(name);
        await assets.AssetKind.SelectOptionAsync("music");
        await assets.AssetWhen.FillAsync("Under a voice.");
        await assets.AssetSource.FillAsync("Generated in the test");
        var added = await Page.RunAndWaitForApiAsync(AssetsRoute, "POST", () => assets.AssetSave.ClickAsync());
        added.Status.ShouldBe(200, await added.TextAsync());
        await Expect(assets.AssetDialog).ToHaveCountAsync(0);

        // It is under Music, and it plays: the sound loads and its time moves.
        var music = assets.AssetGroup.Filter(new() { HasText = "Music" });
        await Expect(music.GetByTestId(DemosTestIds.DemoAssetRow).Filter(new() { HasText = name })).ToHaveCountAsync(1);
        var row = assets.RowNamed(name);
        await Expect(row).ToContainTextAsync("Under a voice.");
        await DemoAssetsPanel.PlayUntilTimeMovesAsync(row);
        var stored = await AssetOnServerAsync(name);
        (await ContentOnServerAsync(stored)).ShouldBe(firstFile);
        var assetRoute = $"{AssetsRoute}/{stored.GetProperty("id").GetString()}";

        // Change its note and its file.
        await row.GetByTestId(DemosTestIds.DemoAssetEdit).ClickAsync();
        await Expect(assets.AssetDialog).ToBeVisibleAsync();
        await assets.AssetWhen.FillAsync("Louder, for the end card.");
        await assets.ChooseFileAsync("journey-bed-2.wav", "audio/wav", secondFile);
        var edited = await Page.RunAndWaitForApiAsync(assetRoute, "PUT", () => assets.AssetSave.ClickAsync());
        edited.Status.ShouldBe(200, await edited.TextAsync());
        await Expect(assets.AssetDialog).ToHaveCountAsync(0);
        await Expect(row).ToContainTextAsync("Louder, for the end card.");
        await Expect(row).ToContainTextAsync("journey-bed-2.wav");
        var replaced = await AssetOnServerAsync(name);
        replaced.GetProperty("fileName").GetString().ShouldBe("journey-bed-2.wav");
        replaced.GetProperty("contentUrl").GetString().ShouldNotBe(stored.GetProperty("contentUrl").GetString());
        (await ContentOnServerAsync(replaced)).ShouldBe(secondFile);

        // Remove it, then Undo.
        await row.GetByTestId(DemosTestIds.DemoAssetEdit).ClickAsync();
        // Undo stays for a few seconds after the DELETE is answered: only the row's going is checked before it is clicked.
        var removed = await Page.RunAndWaitForApiAsync(assetRoute, "DELETE", () => assets.AssetRemove.ClickAsync());
        await Expect(row).ToHaveCountAsync(0);
        var restored = await Page.RunAndWaitForApiAsync($"{assetRoute}/restore", "POST", () => Page.GetByTestId(ComponentTestIds.ToastAction).ClickAsync());
        removed.Status.ShouldBe(200, await removed.TextAsync());
        restored.Status.ShouldBe(200, await restored.TextAsync());
        await Expect(row).ToHaveCountAsync(1);

        // Reload: it is still there, with the changed note and the new file.
        await assets.GotoAsync("SHIP");
        await Expect(row).ToContainTextAsync("Louder, for the end card.");
        await Expect(row).ToContainTextAsync("journey-bed-2.wav");
        (await ContentOnServerAsync(await AssetOnServerAsync(name))).ShouldBe(secondFile);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task MemberPlaysAndDownloadsButCannotChange_WhenAssetsExist_ShouldOfferNeitherAddNorEdit()
    {
        const string name = "Journey member bed";
        const string fileName = "member-bed.wav";
        var assets = new DemoAssetsPanel(Page);
        var file = DemoAssetsPanel.Wav(30);
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await new DemoAssetBuilder(SeedIds.Projects.Mob).WithName(name).OfKind(DemoAssetKind.Music).WithNote("Shared with the team.").WithFile(fileName, "audio/wav", file)
                .InsertAsync(connection, Host.Services.GetRequiredService<IBlobStore>());
        }

        // The admin sees the buttons on the asset by the same locators the member is checked with.
        await assets.GotoAsync("MOB");
        var row = assets.RowNamed(name);
        await Expect(row).ToContainTextAsync("Shared with the team.");
        await Expect(assets.AssetsAdd).ToBeVisibleAsync();
        await Expect(row.GetByTestId(DemosTestIds.DemoAssetEdit)).ToHaveCountAsync(1);

        await SignOutAsync();
        await SignInAsync(TestUser.Priya.Email!, TestUser.Priya.Password!);
        await assets.GotoAsync("MOB");
        await Expect(row).ToContainTextAsync("Shared with the team.");
        await Expect(assets.AssetsAdd).ToHaveCountAsync(0);
        await Expect(row.GetByTestId(DemosTestIds.DemoAssetEdit)).ToHaveCountAsync(0);

        // She can play it, and download the file with its own name and bytes.
        await DemoAssetsPanel.PlayUntilTimeMovesAsync(row);
        var download = await Page.RunAndWaitForDownloadAsync(() => row.GetByTestId(DemosTestIds.DemoAssetDownload).ClickAsync());
        download.SuggestedFilename.ShouldBe(fileName);
        (await File.ReadAllBytesAsync((await download.PathAsync()))).ShouldBe(file);
    }
}
