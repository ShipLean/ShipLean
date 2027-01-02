using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.WorkItem.Feature;

[TestFixture]
public class MeasureTests : SeededAcceptanceTest
{
    [Test]
    public async Task Measure_WhenSetThenGivenAResult_ShouldPersistAcrossReload()
    {
        var screen = new WorkItemScreen(Page);
        var measure = new FeatureMeasurePanel(Page);
        await screen.OpenAsync("SHIP", "SHIP-101");

        await measure.Edit.ClickAsync();
        await measure.What.FillAsync("Returning customers who pay in two taps");
        await measure.Today.FillAsync("0%");
        await measure.Target.FillAsync("20%");
        await measure.By.FillAsync("30 days after release");
        await measure.Source.FillAsync("Checkout events");
        (await screen.SaveAsync(SeedIds.WorkItems.Ship101)).Ok.ShouldBeTrue();
        await Page.ReloadAsync();
        await Expect(measure.WhatView).ToHaveTextAsync("Returning customers who pay in two taps");

        // A result with no day is refused by the server, at the day.
        await measure.Edit.ClickAsync();
        await measure.Value.FillAsync("24%");
        await measure.Met.SelectOptionAsync("met");
        (await screen.SaveAsync(SeedIds.WorkItems.Ship101)).Status.ShouldBe(400);
        await Expect(measure.Error).ToHaveTextAsync("The measure's result needs the day it was read (on).");

        await measure.On.FillAsync("2026-01-31");
        (await screen.SaveAsync(SeedIds.WorkItems.Ship101)).Ok.ShouldBeTrue();
        await Page.ReloadAsync();

        await Expect(measure.Chip).ToHaveTextAsync("Met");
        await Expect(measure.Result).ToContainTextAsync("24%");
        await Expect(measure.Result).ToContainTextAsync("31 Jan");
    }
}
