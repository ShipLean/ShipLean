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
}
