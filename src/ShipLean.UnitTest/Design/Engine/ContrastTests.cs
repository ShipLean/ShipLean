using ShipLean.Application.Features.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design.Engine;

[TestFixture]
public class ContrastTests
{
    private static decimal Ratio(string front, string back)
        => DesignColor.Contrast(DesignColor.Parse(front)!.Value, DesignColor.Parse(back)!.Value);

    [Test]
    public void Contrast_WhenBlackOnWhite_ShouldBe21()
    {
        Ratio("#000000", "#ffffff").ShouldBe(21m);
    }

    [Test]
    public void Contrast_WhenTheSameColour_ShouldBe1()
    {
        Ratio("#336699", "rgb(51 102 153)").ShouldBe(1m);
    }

    [Test]
    public void Contrast_WhenOrderIsSwapped_ShouldBeTheSame()
    {
        Ratio("#0b6b5d", "#ffffff").ShouldBe(Ratio("#ffffff", "#0b6b5d"));
    }

    [Test]
    public void Contrast_WhenRoundingWouldCrossALimit_ShouldRoundDown()
    {
        // 3:1 is the lowest grey on white that reaches it; one step lighter must stay under 3.
        Ratio("#949494", "#ffffff").ShouldBeGreaterThanOrEqualTo(3m);
        Ratio("#959595", "#ffffff").ShouldBeLessThan(3m);
    }

    [Test]
    public void Contrast_WhenGivenTheShipLeanPairs_ShouldMatchTheStandard()
    {
        var tokens = CssTokens.Read(File.ReadAllText(Path.Combine(ShipLean.TestSupport.RepoPaths.Root, "design", "tokens.css")));
        decimal Pair(string front, string back, bool dark)
            => DesignColor.Contrast(DesignColor.Parse(tokens.Resolve(front, dark))!.Value, DesignColor.Parse(tokens.Resolve(back, dark))!.Value);

        Math.Round(Pair("--color-accent-fg", "--color-accent", false), 1).ShouldBe(5.7m);
        Math.Round(Pair("--color-ok", "--color-bg", false), 1).ShouldBe(3.7m);
    }

    [TestCase("#abc", 170, 187, 204)]
    [TestCase("#abcf", 170, 187, 204)]
    [TestCase("#aabbccff", 170, 187, 204)]
    [TestCase("rgb(170, 187, 204)", 170, 187, 204)]
    [TestCase("rgb(170 187 204)", 170, 187, 204)]
    [TestCase("rgba(170, 187, 204, 1)", 170, 187, 204)]
    [TestCase("rgb(170 187 204 / 100%)", 170, 187, 204)]
    [TestCase("RGB(100%, 0%, 0%)", 255, 0, 0)]
    [TestCase("hsl(0, 100%, 50%)", 255, 0, 0)]
    [TestCase("hsl(120 100% 25%)", 0, 127.5, 0)]
    [TestCase("hsla(240deg, 100%, 50%, 1)", 0, 0, 255)]
    public void Parse_WhenGivenAColourWeRead_ShouldGiveItsChannels(string text, double r, double g, double b)
    {
        var color = DesignColor.Parse(text)!.Value;

        color.R.ShouldBe(r, 0.01);
        color.G.ShouldBe(g, 0.01);
        color.B.ShouldBe(b, 0.01);
    }

    [TestCase("red")]
    [TestCase("oklch(60% 0.1 200)")]
    [TestCase("transparent")]
    [TestCase("#12")]
    [TestCase("#12345g")]
    [TestCase("#aabbcc80")]
    [TestCase("rgb(0 0 0 / .5)")]
    [TestCase("rgba(0, 0, 0, 0.5)")]
    [TestCase("hsl(a, b, c)")]
    [TestCase("rgb(1, 2)")]
    [TestCase("color-mix(in srgb, red, blue)")]
    [TestCase("")]
    public void Parse_WhenGivenAnyOtherColour_ShouldReadNothing(string text)
    {
        DesignColor.Parse(text).ShouldBeNull();
    }
}
