using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;

namespace ShipLean.UnitTest.Videos;

[TestFixture]
public class ItemVideoTextTests
{
    [TestCase("Saved cards", "Saved cards.mp4")]
    [TestCase("Q3: what/why?", "Q3- what-why-.mp4")]
    [TestCase("Ends with a dot.", "Ends with a dot.mp4")]
    public void FileName_WhenGivenATitle_ShouldReplaceWhatAFileNameCannotHold(string title, string expected)
    {
        ItemVideoText.FileName(title).ShouldBe(expected);
    }

    [Test]
    public void Title_WhenPaddedAndInLimit_ShouldTrimIt()
    {
        ItemVideoText.Title("  Saved cards  ").ShouldBe("Saved cards");
    }

    [Test]
    public void Title_WhenOver100Characters_ShouldRefuse()
    {
        Should.Throw<ApiException>(() => ItemVideoText.Title(new string('a', 101))).Field.ShouldBe("title");
    }

    [Test]
    public void Description_WhenOver5000BytesOfUtf8_ShouldRefuseEvenUnder5000Characters()
    {
        Should.Throw<ApiException>(() => ItemVideoText.Description(new string('é', 2501))).Field.ShouldBe("description");
    }

    [Test]
    public void Description_WhenItHasWindowsLineBreaks_ShouldKeepThemAsNewlines()
    {
        ItemVideoText.Description("0:00 Intro\r\n1:10 Findings\r\n").ShouldBe("0:00 Intro\n1:10 Findings");
    }

    [Test]
    public void Tags_WhenPaddedRepeatedOrBlank_ShouldTrimAndDropThem()
    {
        ItemVideoText.Tags([" saved cards ", "Checkout", "checkout", "  "]).ShouldBe(["saved cards", "Checkout"]);
    }

    [Test]
    public void Tags_WhenTheyComeToMoreThan500CharactersCountingQuotesAndCommas_ShouldRefuse()
    {
        // 166 + 166 + 166 letters is 498, plus two commas is 500: allowed. A space in one adds two quotes.
        string[] fits = [new string('a', 166), new string('b', 166), new string('c', 166)];
        ItemVideoText.Tags(fits).Count.ShouldBe(3);

        Should.Throw<ApiException>(() => ItemVideoText.Tags([new string('a', 166), new string('b', 166), "c c" + new string('c', 163)])).Field.ShouldBe("tags");
    }

    [TestCase("en", "en")]
    [TestCase(" pt-BR ", "pt-BR")]
    [TestCase("", null)]
    public void Language_WhenACodeOrBlank_ShouldTakeIt(string language, string? expected)
    {
        ItemVideoText.Language(language).ShouldBe(expected);
    }

    [TestCase("english")]
    [TestCase("e")]
    [TestCase("en_US")]
    public void Language_WhenNotACode_ShouldRefuse(string language)
    {
        Should.Throw<ApiException>(() => ItemVideoText.Language(language)).Field.ShouldBe("language");
    }

    [Test]
    public void PlaylistId_WhenItHoldsWhatAnIdCannot_ShouldRefuse()
    {
        Should.Throw<ApiException>(() => ItemVideoText.PlaylistId("list=PL abc")).Field.ShouldBe("playlist_id");
    }

    [TestCase(YouTubeCategory.Education, "27")]
    [TestCase(YouTubeCategory.ScienceAndTechnology, "28")]
    [TestCase(YouTubeCategory.FilmAndAnimation, "1")]
    public void CategoryId_ShouldBeYouTubesId(YouTubeCategory category, string expected)
    {
        ItemVideoText.CategoryId(category).ShouldBe(expected);
    }

    [TestCase("image/png", "Saved cards thumbnail.png")]
    [TestCase("image/jpeg", "Saved cards thumbnail.jpg")]
    public void ThumbnailFileName_ShouldFollowTheVideosName(string contentType, string expected)
    {
        ItemVideoText.ThumbnailFileName("Saved cards.mp4", contentType).ShouldBe(expected);
    }
}
