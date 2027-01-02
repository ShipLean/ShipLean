using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Feature;

// The Feature form's Measure panel.
public sealed class FeatureMeasurePanel(IPage page)
{
    public ILocator Edit => page.GetByTestId(FeatureTestIds.MeasureEdit);

    public ILocator What => page.GetByTestId(FeatureTestIds.MeasureWhat);

    public ILocator Today => page.GetByTestId(FeatureTestIds.MeasureToday);

    public ILocator Target => page.GetByTestId(FeatureTestIds.MeasureTarget);

    public ILocator By => page.GetByTestId(FeatureTestIds.MeasureBy);

    public ILocator Source => page.GetByTestId(FeatureTestIds.MeasureSource);

    public ILocator Value => page.GetByTestId(FeatureTestIds.MeasureValue);

    public ILocator On => page.GetByTestId(FeatureTestIds.MeasureOn);

    public ILocator Met => page.GetByTestId(FeatureTestIds.MeasureMet);

    public ILocator Error => page.GetByTestId(FeatureTestIds.MeasureError);

    public ILocator WhatView => page.GetByTestId(FeatureTestIds.MeasureWhatView);

    public ILocator Result => page.GetByTestId(FeatureTestIds.MeasureResult);

    public ILocator Chip => page.GetByTestId(FeatureTestIds.MeasureChip);
}
