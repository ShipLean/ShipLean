using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Demos;

// A Feature's Demo section (on the Feature's own page) and its Demo page. The band, player, chapters and script are the sprint demo's parts.
public sealed class FeatureDemoScreen(IPage page)
{
    public ILocator Section => page.GetByTestId(FeatureDemoTestIds.FeatureDemoSection);

    public ILocator SectionNote => page.GetByTestId(FeatureDemoTestIds.FeatureDemoSectionNote);

    public ILocator SectionFacts => page.GetByTestId(FeatureDemoTestIds.FeatureDemoSectionFacts);

    public ILocator SectionOpen => page.GetByTestId(FeatureDemoTestIds.FeatureDemoSectionOpen);

    public ILocator SectionCreate => page.GetByTestId(FeatureDemoTestIds.FeatureDemoSectionCreate);

    public ILocator Panel => page.GetByTestId(FeatureDemoTestIds.FeatureDemoPanel);

    public ILocator CoveredItems => page.GetByTestId(FeatureDemoTestIds.FeatureDemoCoveredItem);

    public ILocator CoveredGroups => page.GetByTestId(FeatureDemoTestIds.FeatureDemoCoveredGroup);

    public ILocator StatusBand => page.GetByTestId(DemosTestIds.DemoStatusBand);

    public ILocator StatusMessage => page.GetByTestId(DemosTestIds.DemoStatusMessage);

    public ILocator Create => page.GetByTestId(DemosTestIds.DemoCreate);

    public ILocator CreateBlocked => page.GetByTestId(DemosTestIds.DemoCreateBlocked);

    public ILocator CreateReason => page.GetByTestId(DemosTestIds.DemoCreateReason);

    public ILocator ItemLink => page.GetByTestId(DemosTestIds.DemoItemLink);

    public ILocator Video => page.GetByTestId(DemosTestIds.DemoVideo);

    public ILocator Chapters => page.GetByTestId(DemosTestIds.DemoChapter);

    public ILocator Script => page.GetByTestId(DemosTestIds.DemoScript);

    // The ways to the Demo page from Design > Mock-ups: on the Feature's row, and on its open mock-up.
    public ILocator MockupRowDemo => page.GetByTestId(DesignTestIds.ListRowDemo);

    public ILocator MockupWatchDemo => page.GetByTestId(DesignTestIds.MockupWatchDemo);

    public async Task OpenAsync(string projectKey, string featureKey)
    {
        await page.GotoAsync(Links.FeatureDemo(projectKey, featureKey));
        await Panel.WaitForAsync();
    }

    // Plays the video muted and slowly (the fixture is 8 seconds long, so it outlasts the test's steps), and from here on counts
    // every time the element loads afresh or its playing time goes back.
    public async Task PlayAndWatchAsync()
    {
        await Video.EvaluateAsync(
            """
            async video => {
              const watch = { video, src: video.currentSrc, restarts: 0, rewinds: 0, last: 0 };
              window.demoWatch = watch;
              video.addEventListener('emptied', () => watch.restarts++);
              video.addEventListener('timeupdate', () => {
                if (video.currentTime < watch.last) watch.rewinds++;
                watch.last = video.currentTime;
              });
              video.muted = true;
              video.playbackRate = 0.1;
              await video.play();
            }
            """);
        await page.WaitForFunctionAsync("() => window.demoWatch.video.currentTime > 0.2");
    }

    // The same element still plays the same file, never restarted, and its time moves on from where it is now.
    public async Task ShouldStillBePlayingAsync()
    {
        var at = await Video.EvaluateAsync<double>("video => video.currentTime");
        await page.WaitForFunctionAsync("at => window.demoWatch.video.currentTime > at + 0.2", at);
        var state = await Video.EvaluateAsync<string>(
            """
            video => {
              const watch = window.demoWatch;
              return `same=${video === watch.video} src=${video.currentSrc === watch.src} paused=${video.paused} restarts=${watch.restarts} rewinds=${watch.rewinds}`;
            }
            """);
        state.ShouldBe("same=True src=True paused=False restarts=0 rewinds=0", StringCompareShould.IgnoreCase);
    }
}
