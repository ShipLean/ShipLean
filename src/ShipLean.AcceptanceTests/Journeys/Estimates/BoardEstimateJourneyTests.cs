using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Backlog;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.BoardSettings;
using ShipLean.AcceptanceTests.Pages.Taskboard;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

[TestFixture]
public class BoardEstimateJourneyTests : EstimateJourney
{
    [Test]
    public async Task Board_WhenStoryHasNoEstimate_ShouldShowTheSumOfItsTasks()
    {
        await SwitchToTokensAsync();
        var sprint = SeedIds.Sprints.Sprint24;
        var big = await CreateAsync("feature", "Search by voice");
        var story = await CreateAsync("story", "Say what you want", big, sprint);
        await EstimateAsync(await CreateAsync("task", "Record the words", story, sprint), 60_000);
        await EstimateAsync(await CreateAsync("task", "Run the search", story, sprint), 60_000);
        var small = await CreateAsync("feature", "Search history");
        await EstimateAsync(await CreateAsync("story", "See past searches", small), 50_000);

        var stories = new StoriesBacklog(Page);
        await stories.OpenAsync("SHIP");
        var cell = stories.Row(story.Key).GetByTestId(BacklogTestIds.Points);
        await Expect(Sum(cell)).ToHaveTextAsync("Σ120k");
        await Expect(Own(cell)).ToHaveCountAsync(0);

        var taskboard = new SprintTaskboard(Page);
        await taskboard.OpenAsync("SHIP", sprint);
        var header = taskboard.RowTitled(story.Title).GetByTestId(TaskboardTestIds.RowPoints);
        await Expect(Sum(header)).ToHaveTextAsync("Σ120k");
        await Expect(Own(header)).ToHaveCountAsync(0);

        var board = new BoardScreen(Page);
        await board.OpenAsync("SHIP", "features");
        await Expect(Sum(board.Card(big.Key))).ToHaveTextAsync("Σ120k");
        await Expect(Sum(board.Card(small.Key))).ToHaveTextAsync("Σ50k");
        var styled = new Regex("^rule-");
        await Expect(board.Card(big.Key)).Not.ToHaveAttributeAsync("data-rule", styled);

        var styles = new StylesPane(Page);
        await Page.GotoAsync(Links.BoardSettings("SHIP", "features", "styles"));
        await Expect(styles.Pane).ToBeVisibleAsync();
        await Expect(styles.Add).ToBeEnabledAsync();
        var rules = await styles.Rows.CountAsync();
        await styles.Add.ClickAsync();
        await Expect(styles.Rows).ToHaveCountAsync(rules + 1);
        await styles.ClauseField(rules).SelectOptionAsync("estimateTokens");
        await Page.GetByTestId(BoardSettingsTestIds.StyleCriteria).Nth(rules)
            .GetByTestId(CriteriaTestIds.Op).SelectOptionAsync(">");
        await styles.ClauseValue(rules).FillAsync("100k");
        await Page.GetByTestId(BoardSettingsTestIds.StyleColour).Nth(rules).SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await styles.SaveAndWaitAsync();

        await board.OpenAsync("SHIP", "features");
        await Expect(board.Card(big.Key)).ToHaveAttributeAsync("data-rule", styled);
        await Expect(board.Card(small.Key)).ToBeVisibleAsync();
        await Expect(board.Card(small.Key)).Not.ToHaveAttributeAsync("data-rule", styled);
        // The colour itself: a styled card gets the bar of its rule, an unstyled one has none.
        (await BarAsync(board.Card(big.Key))).ShouldNotBeEmpty();
        (await BarAsync(board.Card(small.Key))).ShouldBeEmpty();
    }

    private static Task<string> BarAsync(ILocator card) =>
        card.EvaluateAsync<string>("el => el.style.getPropertyValue('--sheet-bar')");
}
