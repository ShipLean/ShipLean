using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Demos;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Realtime;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Demos;

// A finished Feature's demo as a member meets it, in a project with sprints off. Each test has a project of its own.
[TestFixture]
public class FeatureDemoJourneyTests : FeatureDemoScenario
{
    private const string Waiting = "Waiting for this Feature's retro analysis.";

    [Test]
    [CancelAfter(240_000)]
    public async Task FeatureDemo_WhenFeatureIsFinishedAndAnalysed_ShouldBeMadeAndPlayed()
    {
        var world = await ArrangeAsync("MADE", finishTop: false);
        var demo = new FeatureDemoScreen(Page);
        var item = new WorkItemScreen(Page);
        await item.OpenAsync(world.ProjectKey, world.Top.Key);
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await Expect(demo.SectionNote).ToHaveTextAsync("Finish this Feature to make its demo.");
        await Expect(demo.SectionCreate).ToHaveCountAsync(0);

        // Finishing the Feature offers the button; pressing it holds the request until there is an analysis.
        await new FieldsStrip(Page).PickStateAsync("Closed");
        (await item.SaveAsync(world.Top.Id)).Ok.ShouldBeTrue();
        await Expect(demo.SectionNote).ToHaveTextAsync("No demo yet. An agent can record a short video of what this Feature changed.");
        await AgeAsync(world.Top);
        await demo.SectionCreate.ClickAsync();
        await Expect(demo.SectionNote).ToHaveTextAsync(Waiting);
        await Page.ReloadAsync();
        await Expect(demo.SectionNote).ToHaveTextAsync(Waiting);
        await demo.SectionOpen.ClickAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "blocked");
        await Expect(demo.StatusMessage).ToHaveTextAsync(Waiting);
        await Expect(demo.Video).ToHaveCountAsync(0);
        (await SessionsAsync(world)).ShouldBe(0);

        // Saving the analysis starts the run by itself, and the open page says so.
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await AnalyseAsync(world);
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "working", new() { Timeout = 30_000 });
        await Expect(demo.ItemLink).ToHaveCountAsync(1);
        (await SessionsAsync(world)).ShouldBe(1);
        var sent = await DeliveredAsync(world);
        sent.ShouldContain(TopTitle);
        sent.ShouldContain(ChildTitle);

        // The agent uploads: one chapter for each Feature, the script and the stories covered, and all of it survives a reload.
        await DeliverAsync(world, "Checkout asks only for an email address.");
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "ready", new() { Timeout = 30_000 });
        await Page.ReloadAsync();
        await Expect(demo.StatusMessage).ToHaveTextAsync($"The demo for {TopTitle} is ready.");
        await Expect(demo.Chapters).ToHaveCountAsync(2);
        await Expect(demo.Chapters.Nth(0)).ToContainTextAsync(TopTitle);
        await Expect(demo.Chapters.Nth(0)).ToContainTextAsync(world.Top.Key);
        await Expect(demo.Chapters.Nth(1)).ToContainTextAsync(ChildTitle);
        await Expect(demo.Chapters.Nth(1)).ToContainTextAsync(world.Child.Key);
        await Expect(demo.Script).ToContainTextAsync("Checkout asks only for an email address.");
        await Expect(demo.CoveredGroups).ToContainTextAsync([ChildTitle]);
        await Expect(demo.CoveredItems).ToContainTextAsync([world.TopStory.Title, world.ChildStory.Title]);

        // The video plays, and a change to a story under the Feature reaches the page without restarting it.
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await demo.PlayAndWatchAsync();
        await ChangeAsync(world.ChildStory, new { title = new { value = "Pay with a watch" } });
        await Expect(demo.CoveredItems.Filter(new() { HasText = "Pay with a watch" })).ToHaveCountAsync(1);
        await demo.ShouldStillBePlayingAsync();

        // Back on the Feature, the section has the video's facts.
        await item.OpenAsync(world.ProjectKey, world.Top.Key);
        await Expect(demo.SectionFacts).ToContainTextAsync("0:08 · 2 chapters");
        await Expect(demo.SectionCreate).ToHaveCountAsync(0);

        // The other way in: a Feature with a mock-up has a row on Design > Mock-ups, and the row and the open mock-up both lead to the demo.
        await AddMockupAsync(world.Top);
        await Page.GotoAsync(DesignShell.MockupsPath(world.ProjectKey));
        await Expect(demo.MockupRowDemo).ToHaveTextAsync(new Regex(@"Demo\s*0:08"));
        await demo.MockupRowDemo.ClickAsync();
        await Expect(Page).ToHaveURLAsync(BaseUrl + Links.FeatureDemo(world.ProjectKey, world.Top.Key));
        await Expect(demo.Video).ToHaveCountAsync(1);

        await Page.GotoAsync(DesignShell.MockupPath(world.ProjectKey, world.Top.Key));
        await demo.MockupWatchDemo.ClickAsync();
        await Expect(Page).ToHaveURLAsync(BaseUrl + Links.FeatureDemo(world.ProjectKey, world.Top.Key));
        await Expect(demo.Video).ToHaveCountAsync(1);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task FeatureDemo_WhenFeatureIsReopened_ShouldSayItIsFromBefore()
    {
        const string FromBefore = "This demo is from before the Feature was reopened.";
        var world = await ArrangeReadyAsync("BACK");
        var demo = new FeatureDemoScreen(Page);
        var item = new WorkItemScreen(Page);
        await item.OpenAsync(world.ProjectKey, world.Top.Key);
        await Expect(demo.SectionFacts).ToContainTextAsync("2 chapters");
        await Expect(demo.SectionFacts).Not.ToContainTextAsync(FromBefore);

        await new FieldsStrip(Page).PickStateAsync("Active");
        (await item.SaveAsync(world.Top.Id)).Ok.ShouldBeTrue();
        await Expect(demo.SectionFacts).ToContainTextAsync(FromBefore);
        await Page.ReloadAsync();
        await Expect(demo.SectionFacts).ToContainTextAsync(FromBefore);

        await demo.SectionOpen.ClickAsync();
        await Expect(demo.StatusMessage).ToHaveTextAsync(FromBefore);
        await Expect(demo.StatusBand).ToContainTextAsync("Finish the Feature again to remake it.");
        await Expect(demo.Video).ToHaveCountAsync(1);
        await Expect(demo.Chapters).ToHaveCountAsync(2);
        await Expect(demo.Create).ToHaveCountAsync(0);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task FeatureDemo_WhenRemade_ShouldPlayTheOldVideoUntilTheNewOneLands()
    {
        var world = await ArrangeReadyAsync("REDO");
        await MoveAsync(world.ProjectId, world.Top, "inProgress");
        await FinishAsync(world.ProjectId, world.Top);
        var demo = new FeatureDemoScreen(Page);
        await demo.OpenAsync(world.ProjectKey, world.Top.Key);
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await Expect(demo.StatusMessage).ToHaveTextAsync("This demo is from before the Feature was reopened.");
        await Expect(demo.Create).ToHaveTextAsync("Remake demo");
        var oldVideo = await demo.Video.GetAttributeAsync("src");

        // Asked again: it waits for a new analysis, and the old video stays.
        await demo.Create.ClickAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "blocked");
        await Expect(demo.StatusMessage).ToHaveTextAsync(Waiting);
        await Page.ReloadAsync();
        await Expect(demo.StatusMessage).ToHaveTextAsync(Waiting);
        await Expect(demo.Video).ToHaveAttributeAsync("src", oldVideo!);

        // The analysis starts the agent while the old video plays on.
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await demo.PlayAndWatchAsync();
        await AnalyseAsync(world);
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "working", new() { Timeout = 30_000 });
        await demo.ShouldStillBePlayingAsync();
        await Expect(demo.Script).ToContainTextAsync("First cut.");

        await DeliverAsync(world, "Second cut.");
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "ready", new() { Timeout = 30_000 });
        await Expect(demo.Video).Not.ToHaveAttributeAsync("src", oldVideo!);
        await Page.ReloadAsync();
        await Expect(demo.StatusMessage).ToHaveTextAsync($"The demo for {TopTitle} is ready.");
        await Expect(demo.Script).ToContainTextAsync("Second cut.");
        await Expect(demo.Script).Not.ToContainTextAsync("First cut.");
        await Expect(demo.Video).Not.ToHaveAttributeAsync("src", oldVideo!);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task FeatureDemo_WhenSprintsAreBackOn_ShouldStillPlay()
    {
        var world = await ArrangeReadyAsync("AGN");

        // The admin turns sprints back on, in the project's settings.
        var settings = await (await AdminAsync()).NewPageAsync();
        await settings.GotoAsync(Links.ProjectSettings(world.ProjectKey, "general"));
        await settings.GetByTestId(SettingsTestIds.SprintsEnabled).CheckAsync();
        var saved = await settings.RunAndWaitForApiAsync(
            $"/api/projects/{world.ProjectId}/settings", "PUT", () => settings.GetByTestId(SettingsTestIds.Save).ClickAsync());
        saved.Ok.ShouldBeTrue(await saved.TextAsync());
        await settings.ReloadAsync();
        await Expect(settings.GetByTestId(SettingsTestIds.SprintsEnabled)).ToBeCheckedAsync();
        await settings.CloseAsync();

        var demo = new FeatureDemoScreen(Page);
        await new WorkItemScreen(Page).OpenAsync(world.ProjectKey, world.Top.Key);
        await Expect(demo.SectionFacts).ToContainTextAsync("2 chapters");

        // A finished Feature with no video, the one under it, would offer Create with sprints off. Now it has no Demo section at all.
        var childRead = await Page.RunAndWaitForApiAsync(
            $"/api/projects/{world.ProjectId}/work-items/by-key/{world.Child.Key}/demo", "GET",
            () => Page.GotoAsync(Links.WorkItem(world.ProjectKey, world.Child.Key)));
        var child = JsonNode.Parse(await childRead.TextAsync())!;
        child["show"]!.GetValue<bool>().ShouldBeFalse();
        child["actions"]!["canCreate"]!.GetValue<bool>().ShouldBeFalse();
        await Expect(demo.Section).ToHaveCountAsync(0);

        // The Demo page of the Feature that has a video says why there can be no new one.
        await new WorkItemScreen(Page).OpenAsync(world.ProjectKey, world.Top.Key);
        await demo.SectionOpen.ClickAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "ready");
        await Expect(demo.CreateReason).ToHaveTextAsync("This project plans in sprints. Make a demo from a closed sprint.");
        await Expect(demo.CreateBlocked).ToBeDisabledAsync();
        await Expect(demo.Create).ToHaveCountAsync(0);
        await demo.PlayAndWatchAsync();
        await demo.ShouldStillBePlayingAsync();
    }
}
