using System.Net;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Boards.View;

// The tags of the SHIP boards as the seed lays them out, and filtering by them. Nothing here writes.
[TestFixture]
public class BoardViewTagsApiTests : ApiFixture
{
    private static readonly Guid Stories = SeedIds.Boards.ShipStories;

    private static readonly (string Name, int Count)[] SeedTags = [("Mobile", 4), ("Payments", 4), ("Feedback Ticket", 2), ("Security", 2), ("Tech debt", 2), ("Blocked", 1)];

    [Test]
    public async Task StoriesBoard_WhenLoaded_ShouldCountEachTagOnItsCards()
    {
        var board = await Api.BoardAsync(Stories);

        board.Tags.Select(t => (t.Name, t.Count)).ShouldBe(SeedTags);
        board.UntaggedCount.ShouldBe(31);
    }

    [Test]
    public async Task StoriesBoard_WhenFiltered_ShouldStillCountEveryCardsTags()
    {
        var filtered = await Api.BoardAsync(Stories, "?tag=Mobile&q=passkey");

        filtered.Cards().Select(c => c.Key).ShouldBe(["SHIP-129"]);
        filtered.Tags.Select(t => (t.Name, t.Count)).ShouldBe(SeedTags);
        filtered.UntaggedCount.ShouldBe(31);
    }

    [Test]
    public async Task StoriesBoard_WhenOneTagGiven_ShouldShowOnlyItsCardsAndKeepCounts()
    {
        var board = await Api.BoardAsync(Stories, "?tag=mObIlE");

        board.Cards().Select(c => c.Key).ShouldBe(["SHIP-118", "SHIP-129", "SHIP-151", "SHIP-153"], ignoreOrder: true);
        board.Columns.Sum(c => c.Count).ShouldBe((await Api.BoardAsync(Stories)).Columns.Sum(c => c.Count));
        board.Columns.Sum(c => c.HiddenCount).ShouldBe(board.Columns.Sum(c => c.Count) - 4);
        board.Tags.Select(t => (t.Name, t.Count)).ShouldBe(SeedTags);
    }

    [Test]
    public async Task StoriesBoard_WhenSeveralTagsGiven_ShouldShowCardsWithAnyOfThem()
    {
        var board = await Api.BoardAsync(Stories, "?tag=Blocked&tag=Security&tag=&tag=%20");

        board.Cards().Select(c => c.Key).ShouldBe(["SHIP-129", "SHIP-131", "SHIP-170"], ignoreOrder: true);
    }

    [Test]
    public async Task StoriesBoard_WhenMatchIsAll_ShouldShowOnlyCardsWithEveryTag()
    {
        var all = await Api.BoardAsync(Stories, "?tag=Mobile&tag=Blocked&match=ALL");
        var withUntagged = await Api.BoardAsync(Stories, "?tag=Mobile&tag=Blocked&match=all&untagged=true");

        all.Cards().Select(c => c.Key).ShouldBe(["SHIP-129"]);
        withUntagged.Cards().Select(c => c.Key).ShouldBe(["SHIP-129"]);
    }

    [Test]
    public async Task StoriesBoard_WhenUntaggedGiven_ShouldShowCardsWithNoTags()
    {
        var alone = await Api.BoardAsync(Stories, "?untagged=true");
        var withTag = await Api.BoardAsync(Stories, "?untagged=true&tag=Blocked");
        var allAlone = await Api.BoardAsync(Stories, "?untagged=true&match=all");

        var tagged = new HashSet<string> { "SHIP-138", "SHIP-141", "SHIP-129", "SHIP-151", "SHIP-153", "SHIP-158", "SHIP-160", "SHIP-162", "SHIP-163", "SHIP-170", "SHIP-124", "SHIP-118", "SHIP-131" };
        var aloneKeys = alone.Cards().Select(c => c.Key).ToList();
        aloneKeys.ShouldNotBeEmpty();
        aloneKeys.ShouldNotContain(k => tagged.Contains(k));
        aloneKeys.ShouldContain("SHIP-144");
        withTag.Cards().Select(c => c.Key).ShouldBe(aloneKeys.Append("SHIP-129"), ignoreOrder: true);
        allAlone.Cards().Select(c => c.Key).ShouldBe(aloneKeys, ignoreOrder: true);
    }

    [Test]
    public async Task StoriesBoard_WhenTagAndKeywordGiven_ShouldApplyBoth()
    {
        var board = await Api.BoardAsync(Stories, "?tag=Mobile&q=biometric");

        board.Cards().Select(c => c.Key).ShouldBe(["SHIP-153"]);
    }

    [Test]
    public async Task StoriesBoard_WhenMatchIsUnknown_ShouldBeValidationError()
    {
        using var response = await Api.GetAsync($"api/boards/{Stories}?tag=Mobile&match=some");

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("match");
        error.Error.ShouldBe("The match filter must be any or all.");
    }

    [Test]
    public async Task FeaturesBoard_WhenNoCardHasATag_ShouldHaveNoTags()
    {
        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures);

        board.Tags.ShouldBeEmpty();
        board.UntaggedCount.ShouldBe(board.Columns.Sum(c => c.Count));
    }
}
