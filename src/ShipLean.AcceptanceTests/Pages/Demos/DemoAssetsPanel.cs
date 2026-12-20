using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Demos;

// The Assets panel on a project's Demos settings tab, and the dialogs it opens (add or edit an asset, play a clip).
public sealed class DemoAssetsPanel(IPage page)
{
    public ILocator AssetsPanel => page.GetByTestId(DemosTestIds.DemoAssetsPanel);

    public ILocator AssetsAdd => page.GetByTestId(DemosTestIds.DemoAssetsAdd);

    public ILocator AssetsEmpty => page.GetByTestId(DemosTestIds.DemoAssetsEmpty);

    public ILocator AssetGroup => page.GetByTestId(DemosTestIds.DemoAssetGroup);

    public ILocator AssetRow => page.GetByTestId(DemosTestIds.DemoAssetRow);

    public ILocator AssetPreview => page.GetByTestId(DemosTestIds.DemoAssetPreview);

    public ILocator AssetPlay => page.GetByTestId(DemosTestIds.DemoAssetPlay);

    public ILocator AssetSeek => page.GetByTestId(DemosTestIds.DemoAssetSeek);

    public ILocator AssetPlayError => page.GetByTestId(DemosTestIds.DemoAssetPlayError);

    public ILocator AssetVideoDialog => page.GetByTestId(DemosTestIds.DemoAssetVideoDialog);

    public ILocator AssetVideo => page.GetByTestId(DemosTestIds.DemoAssetVideo);

    public ILocator AssetNoNote => page.GetByTestId(DemosTestIds.DemoAssetNoNote);

    public ILocator AssetDownload => page.GetByTestId(DemosTestIds.DemoAssetDownload);

    public ILocator AssetEdit => page.GetByTestId(DemosTestIds.DemoAssetEdit);

    public ILocator AssetDialog => page.GetByTestId(DemosTestIds.DemoAssetDialog);

    public ILocator AssetFile => page.GetByTestId(DemosTestIds.DemoAssetFile);

    public ILocator AssetFileError => page.GetByTestId(DemosTestIds.DemoAssetFileError);

    public ILocator AssetProgress => page.GetByTestId(DemosTestIds.DemoAssetProgress);

    public ILocator AssetUploadCancel => page.GetByTestId(DemosTestIds.DemoAssetUploadCancel);

    public ILocator AssetName => page.GetByTestId(DemosTestIds.DemoAssetName);

    public ILocator AssetNameError => page.GetByTestId(DemosTestIds.DemoAssetNameError);

    public ILocator AssetKind => page.GetByTestId(DemosTestIds.DemoAssetKind);

    public ILocator AssetWhen => page.GetByTestId(DemosTestIds.DemoAssetWhen);

    public ILocator AssetSource => page.GetByTestId(DemosTestIds.DemoAssetSource);

    public ILocator AssetError => page.GetByTestId(DemosTestIds.DemoAssetError);

    public ILocator AssetSave => page.GetByTestId(DemosTestIds.DemoAssetSave);

    public ILocator AssetCancel => page.GetByTestId(DemosTestIds.DemoAssetCancel);

    public ILocator AssetRemove => page.GetByTestId(DemosTestIds.DemoAssetRemove);

    // A WAV file of silence, 8000 samples a second, mono, 16 bits, a whole number of seconds long. Tests use 30 seconds or more: the length is what gives a slow machine time to be seen playing before the sound ends and the player goes back to the start.
    public static byte[] Wav(int seconds)
    {
        const int rate = 8000;
        var dataLength = seconds * rate * 2;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataLength);
        writer.Write(new byte[dataLength]);
        writer.Flush();
        return stream.ToArray();
    }

    public async Task GotoAsync(string projectKey)
    {
        await page.GotoAsync(Links.ProjectSettings(projectKey, "demos"));
        await AssetsPanel.WaitForAsync();
    }

    // The row of the asset with this name.
    public ILocator RowNamed(string name) => AssetRow.Filter(new() { HasText = name });

    public Task ChooseFileAsync(string fileName, string mimeType, byte[] bytes) =>
        AssetFile.SetInputFilesAsync(new FilePayload { Name = fileName, MimeType = mimeType, Buffer = bytes });

    // Plays the row's sound for real: waits until its audio element has loaded (the row shows its length), presses play, and waits until the seek bar says the time has moved.
    public static async Task PlayUntilTimeMovesAsync(ILocator row)
    {
        var play = row.GetByTestId(DemosTestIds.DemoAssetPlay);
        await Assertions.Expect(play).ToContainTextAsync(new Regex(@"\d:\d\d"));
        await play.ClickAsync();
        await Assertions.Expect(row.GetByTestId(DemosTestIds.DemoAssetSeek)).ToHaveAttributeAsync("aria-valuetext", new Regex(@"^(?!0:00 )\d+:\d\d of \d+:\d\d$"));
        await play.ClickAsync();
        await Assertions.Expect(play).ToHaveAttributeAsync("aria-label", new Regex("^Play "));
    }
}
