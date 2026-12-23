using ShipLean.Application.Features.Retros.Analysis.Record;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;

namespace ShipLean.UnitTest.Retros;

public class RetroActionBodyComposerTests
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    private static readonly Dictionary<Guid, string> Sources = new() { [First] = "SHIP-12", [Second] = "SHIP-14" };

    [Test]
    public void Compose_WhenEverythingGiven_ShouldWriteTheFiveSections()
    {
        var body = RetroActionBodyComposer.Compose(Brief(), Fix(), Evidence(2, "SHIP-12", "SHIP-14"), Sources);

        const string Sections = """
            ## Problem

            Checks run late.

            ## What it looks like

            - **SHIP-12:** It failed after the merge.
            - **SHIP-14:** It failed in review.

            ## Options

            1. **Run it first (recommended).** Before the step.
            2. **Delete it.** Nothing needs it.

            ## Questions to settle

            - Who owns it?

            ## Retro evidence

            2 points from 2 items, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
            """;
        body.Description.ShouldBe(Text(Sections));
        body.AcceptanceCriteria.ShouldBe(["A late check is not possible", "The check is named"]);
        body.Question.ShouldBe("Which option should this action item take? Recommended: Run it first.");
        body.Options.ShouldBe(["Run it first", "Delete it"]);
        body.Comment.ShouldBe(Text($"""
            More evidence from a retro analysis for: Move the check

            {Sections}

            ## Acceptance criteria

            - A late check is not possible
            - The check is named
            """));
    }

    [Test]
    public void Compose_WhenNoQuestions_ShouldLeaveTheSectionOut()
    {
        var body = RetroActionBodyComposer.Compose(Brief() with { Questions = [] }, Fix(), Evidence(2, "SHIP-12", "SHIP-14"), Sources);

        body.Description.ShouldBe(Text("""
            ## Problem

            Checks run late.

            ## What it looks like

            - **SHIP-12:** It failed after the merge.
            - **SHIP-14:** It failed in review.

            ## Options

            1. **Run it first (recommended).** Before the step.
            2. **Delete it.** Nothing needs it.

            ## Retro evidence

            2 points from 2 items, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
            """));
    }

    [Test]
    public void Compose_WhenPartlyEnforced_ShouldSayWhatCoversIt()
    {
        var fix = Fix() with { Enforcement = RetroEnforcement.Partly, EnforcedBy = "A check in CI" };

        var body = RetroActionBodyComposer.Compose(Brief() with { Questions = [] }, fix, Evidence(2, "SHIP-12", "SHIP-14"), Sources);

        body.Description.ShouldBe(Text("""
            ## Problem

            Checks run late.

            Partly covered today by: A check in CI

            ## What it looks like

            - **SHIP-12:** It failed after the merge.
            - **SHIP-14:** It failed in review.

            ## Options

            1. **Run it first (recommended).** Before the step.
            2. **Delete it.** Nothing needs it.

            ## Retro evidence

            2 points from 2 items, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
            """));
    }

    [Test]
    public void Compose_WhenPointIsFromASprintRetro_ShouldNameTheSprint()
    {
        var sources = new Dictionary<Guid, string> { [First] = "Sprint 9 retro", [Second] = "Sprint 9 retro" };

        var body = RetroActionBodyComposer.Compose(Brief() with { Questions = [] }, Fix(), Evidence(2), sources);

        body.Description.ShouldBe(Text("""
            ## Problem

            Checks run late.

            ## What it looks like

            - **Sprint 9 retro:** It failed after the merge.
            - **Sprint 9 retro:** It failed in review.

            ## Options

            1. **Run it first (recommended).** Before the step.
            2. **Delete it.** Nothing needs it.

            ## Retro evidence

            2 points, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
            """));
    }

    [Test]
    public void Compose_WhenTextHasLineBreaks_ShouldKeepOneListItem()
    {
        var brief = new RetroActionBrief(
            "Checks run late.",
            [new RetroActionExample(First, "It failed\r\nafter the merge."), new RetroActionExample(Second, "It failed\n\n  in review.")],
            [new RetroActionOption("Run it\nfirst", "Before\rthe step.", true), new RetroActionOption("Delete it", "Nothing\nneeds it.", false)],
            ["Who\nowns it?"],
            ["A late check\nis not possible"]);

        var body = RetroActionBodyComposer.Compose(brief, Fix(), Evidence(2, "SHIP-12", "SHIP-14"), Sources);

        const string Sections = """
            ## Problem

            Checks run late.

            ## What it looks like

            - **SHIP-12:** It failed after the merge.
            - **SHIP-14:** It failed in review.

            ## Options

            1. **Run it first (recommended).** Before the step.
            2. **Delete it.** Nothing needs it.

            ## Questions to settle

            - Who owns it?

            ## Retro evidence

            2 points from 2 items, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
            """;
        body.Description.ShouldBe(Text(Sections));
        body.Question.ShouldBe("Which option should this action item take? Recommended: Run it first.");
        body.Options.ShouldBe(["Run it first", "Delete it"]);
        body.Comment.ShouldEndWith("## Acceptance criteria\n\n- A late check is not possible");
    }

    [Test]
    public void Compose_WhenOnePointAndOneItem_ShouldUseTheSingular()
    {
        var body = RetroActionBodyComposer.Compose(Brief(), Fix(), Evidence(1, "SHIP-12"), Sources);

        body.Description.ShouldEndWith("## Retro evidence\n\n1 point from 1 item, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.");
    }

    private static RetroActionBrief Brief()
        => new(
            "Checks run late.",
            [new RetroActionExample(First, "It failed after the merge."), new RetroActionExample(Second, "It failed in review.")],
            [new RetroActionOption("Run it first", "Before the step.", true), new RetroActionOption("Delete it", "Nothing needs it.", false)],
            ["Who owns it?"],
            ["A late check is not possible", "The check is named"]);

    private static RetroAnalysisFix Fix()
        => new("p1", "Move the check", RetroFixType.Analyzer, RetroEnforcement.NotCaught, null, "Because.", null);

    private static RetroEvidence Evidence(int points, params string[] items)
        => new(points, items, [], [], [], new DateTimeOffset(2026, 3, 1, 23, 30, 0, TimeSpan.Zero), new DateTimeOffset(2026, 3, 4, 0, 30, 0, TimeSpan.Zero));

    private static string Text(string raw) => raw.ReplaceLineEndings("\n");
}
