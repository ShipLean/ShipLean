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
}
