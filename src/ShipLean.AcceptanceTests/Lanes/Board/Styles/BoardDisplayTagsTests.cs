using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;

namespace ShipLean.AcceptanceTests.Lanes.Board.Styles;

// The Display tags checkbox on the seeded boards. The two tests share a user and a database, so each unticks a
// different board.
[TestFixture]
public class BoardDisplayTagsTests : SeededAcceptanceTest
{
    [Test]
    public async Task Board_WhenDisplayTagsIsUnticked_ShouldHideTagsAfterAReloadAndOnlyForThatPerson()
    {
        var board = new BoardScreen(Page);
        var tags = new BoardTagDisplay(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(tags.Checkbox).ToBeCheckedAsync();
        await Expect(tags.CardTags.First).ToBeVisibleAsync();

        await tags.ToggleAsync();

        await Expect(tags.Checkbox).Not.ToBeCheckedAsync();
        await Expect(tags.CardTags).ToHaveCountAsync(0);
        await Page.ReloadAsync();
        await Expect(board.Headers.First).ToBeVisibleAsync();
        await Expect(tags.Checkbox).Not.ToBeCheckedAsync();
        await Expect(tags.CardTags).ToHaveCountAsync(0);
        (await BoardTagDisplay.TomSeesTagsAsync(Page, BaseUrl, Links.Board("SHIP", "stories"))).ShouldBeTrue();
    }

    [Test]
    public async Task Board_WhenDisplayTagsIsUntickedOnFeatures_ShouldLeaveTheStoriesBoardAlone()
    {
        var board = new BoardScreen(Page);
        var tags = new BoardTagDisplay(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Headers.First).ToBeVisibleAsync();
        var storiesTicked = await tags.Checkbox.IsCheckedAsync();
        var storiesTagCount = await tags.CardTags.CountAsync();

        await board.OpenAsync("SHIP", "features");
        await Expect(board.Headers.First).ToBeVisibleAsync();
        var featuresTicked = await tags.Checkbox.IsCheckedAsync();
        await tags.ToggleAsync();
        await Expect(tags.Checkbox).ToBeCheckedAsync(new LocatorAssertionsToBeCheckedOptions { Checked = !featuresTicked });

        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Headers.First).ToBeVisibleAsync();
        await Expect(tags.Checkbox).ToBeCheckedAsync(new LocatorAssertionsToBeCheckedOptions { Checked = storiesTicked });
        await Expect(tags.CardTags).ToHaveCountAsync(storiesTagCount);
    }
}
