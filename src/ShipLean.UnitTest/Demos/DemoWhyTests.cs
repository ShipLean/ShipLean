using ShipLean.Application.Features.Demos.Data;

namespace ShipLean.UnitTest.Demos;

[TestFixture]
public class DemoWhyTests
{
    [Test]
    public void Extract_WhenWhySectionBetweenHeadings_ShouldReturnItsText()
    {
        var parts = DemoWhy.Extract("Intro.\n\n## Why\n\nShoppers drop out.\nThree steps is too many.\n\n## Plan\n\nBuild it.");

        parts.Why.ShouldBe("Shoppers drop out.\nThree steps is too many.");
    }

    [Test]
    public void Extract_WhenNoWhySection_ShouldBeNull()
    {
        DemoWhy.Extract("## Plan\n\nBuild it.\n\n## Risks\n\nNone.").ShouldBe(new DemoWhyParts(null, null));
    }

    [Test]
    public void Extract_WhenDescriptionEmpty_ShouldBeNull()
    {
        DemoWhy.Extract(string.Empty).ShouldBe(new DemoWhyParts(null, null));
    }

    [Test]
    public void Extract_WhenWhyIsTheLastSection_ShouldRunToTheEnd()
    {
        DemoWhy.Extract("## Plan\n\nBuild it.\n\n## Why\n\nBecause.\r\nAnd more.\n").Why.ShouldBe("Because.\nAnd more.");
        DemoWhy.Extract("## Why\n\nBecause.\nAnd more.").Why.ShouldBe("Because.\nAnd more.");
    }

    [Test]
    public void Extract_WhenWhyHeadingEmpty_ShouldBeNull()
    {
        DemoWhy.Extract("## Why\n\n## Plan\n\nBuild it.").Why.ShouldBeNull();
    }

    [Test]
    public void Extract_WhenWhyHeadingIsInsideACodeFence_ShouldNotCountAsASection()
    {
        var parts = DemoWhy.Extract("## Plan\n\n```md\n## Why\n\nNot a section.\n```\n");

        parts.Why.ShouldBeNull();
    }

    [Test]
    public void Extract_WhenNextHeadingIsInsideACodeFence_ShouldKeepReadingTheSection()
    {
        var parts = DemoWhy.Extract("## Why\n\nBefore.\n\n```md\n## Not a heading\n```\n\nAfter.\n\n## Plan\n\nBuild it.");

        parts.Why.ShouldBe("Before.\n\n```md\n## Not a heading\n```\n\nAfter.");
    }

    [Test]
    public void Extract_WhenMeasureWithToConfirm_ShouldBeNoMeasure()
    {
        var parts = DemoWhy.Extract("## Why\n\nBecause.\n\n- **Measure (to confirm):** Checkout completion rate.\n\n## Plan\n");

        parts.ShouldBe(new DemoWhyParts("Because.", null));
    }

    [TestCase("- **Measure:** To confirm. Suggested: decks presented a week.")]
    [TestCase("- **Measure:** Videos made a week. Usage measure to confirm.")]
    [TestCase("- **Measure:** Completion rate (TO BE CONFIRMED).")]
    [TestCase("- **Measure:** Completion rate, still to\n  confirm.")]
    [TestCase("- **Measure:** TBD.")]
    [TestCase("- **Measure:** _To confirm._")]
    [TestCase("- **Measure:** *TBD*")]
    [TestCase("- **Measure (TBC):** Completion rate.")]
    [TestCase("- **Measure:** To confirm.\n\n  Perhaps decks a week, to confirm.")]
    [TestCase("- **Measure:** To confirm.\r\n  Suggested: orders.")]
    public void Extract_WhenMeasureSaysToConfirm_ShouldBeNoMeasureAndLeaveTheLineOut(string line)
    {
        var parts = DemoWhy.Extract($"## Why\n\nBecause.\n\n{line}");

        parts.ShouldBe(new DemoWhyParts("Because.", null));
    }

    [TestCase("- **Measure:** Seconds to confirm a booking, from the events.", "Seconds to confirm a booking, from the events.")]
    [TestCase("- **Measure (proposed):** Orders a week.", "Orders a week.")]
    [TestCase("- **Measure**: Orders a week.", "Orders a week.")]
    [TestCase("1. **Measure** Orders a week.", "Orders a week.")]
    public void Extract_WhenTheMeasureIsDecided_ShouldGiveItAndLeaveTheLineOut(string line, string measure)
    {
        DemoWhy.Extract($"## Why\n\nBecause.\n\n{line}").ShouldBe(new DemoWhyParts("Because.", measure));
    }

    [TestCase("**Problem:** Slow. **Who:** Buyers. **Measure:** Orders a week.", "**Problem:** Slow. **Who:** Buyers.", "Orders a week.")]
    [TestCase("We **measure twice** and cut once.", "We **measure twice** and cut once.", null)]
    [TestCase("We can't **measure** this.\n\n- **Measure:** Orders a week.", "We can't **measure** this.", "Orders a week.")]
    [TestCase("  - **Measure:** Orders a week.\n  - **Who:** Buyers.", "- **Who:** Buyers.", "Orders a week.")]
    [TestCase("- **Measure:** Orders a week.\r\n- **Who:** Buyers.", "- **Who:** Buyers.", "Orders a week.")]
    [TestCase("**Measure:** Orders a week.\n### Risks\nNone.", "### Risks\nNone.", "Orders a week.")]
    public void Extract_WhenTheMeasureStandsBesideOtherText_ShouldKeepTheRestOfTheWhy(string section, string why, string? measure)
    {
        DemoWhy.Extract($"## Why\n\n{section}").ShouldBe(new DemoWhyParts(why, measure));
    }

    [Test]
    public void Extract_WhenMeasureHasLinesUnderIt_ShouldTakeThemOutOfTheWhy()
    {
        var parts = DemoWhy.Extract("## Why\n\n- **Problem:** Slow.\n- **Measure:** Orders a week.\n  From the table.\n  - to confirm: the period\n- **Who:** Buyers.");

        parts.ShouldBe(new DemoWhyParts("- **Problem:** Slow.\n- **Who:** Buyers.", "Orders a week. From the table."));
    }

    [Test]
    public void Extract_WhenTheWhyIsOnlyTheMeasure_ShouldHaveNoWhy()
    {
        var parts = DemoWhy.Extract("## Why\n\n**Measure:** Orders a week.");

        parts.ShouldBe(new DemoWhyParts(null, "Orders a week."));
    }

    [TestCase(null)]
    [TestCase("## Plan\n\nBuild it.")]
    public void Extract_WhenTheFieldIsSetAndThereIsNoWhy_ShouldStillGiveItsLine(string? description)
    {
        var parts = DemoWhy.Extract(description, """{"what":"Orders","today":"3","target":"40","by":"31 Dec 2026","source":"the orders table","result":null}""");

        parts.ShouldBe(new DemoWhyParts(null, "Orders · today 3 · target 40 · by 31 Dec 2026 · from the orders table"));
    }

    [Test]
    public void Extract_WhenMeasureWithoutToConfirm_ShouldReturnTheText()
    {
        var parts = DemoWhy.Extract("## Why\n\nBecause.\n\n- **Measure:** Checkout completion rate.\n  Weekly, from the funnel.\n- **Other:** x");

        parts.Measure.ShouldBe("Checkout completion rate. Weekly, from the funnel.");
    }

    [Test]
    public void Extract_WhenMeasureIsOutsideTheWhySection_ShouldBeNull()
    {
        var parts = DemoWhy.Extract("## Why\n\nBecause.\n\n## Plan\n\n- **Measure:** Elsewhere.");

        parts.Measure.ShouldBeNull();
    }
}
