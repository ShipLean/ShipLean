using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Architecture.Mcp.Planning;

// Guard rails for the planning guide's text: it may name only tools and fields that exist, and no vendor or client.
// The self-tests run the same scans over fixture files that break each rule, so the rules can fail.
[TestFixture]
public class GuideRulesTests
{
    private static IReadOnlyDictionary<string, string> Fixture(string name)
        => new Dictionary<string, string> { [name] = File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.UnitTest", "Architecture", "Mcp", "Planning", "Fixtures", name)) };

    [Test]
    public void Guide_ShouldNameOnlyRegisteredTools()
    {
        var files = GuideScan.GuideFiles();

        files.Count.ShouldBe(11);
        GuideScan.UnregisteredTokens(files, GuideScan.RegisteredNames()).ShouldBeEmpty("Write a name that is not a tool, prompt, parameter or field without backticks.");
    }

    [Test]
    public void Guard_WhenGuideNamesUnknownTool_ShouldFail()
    {
        GuideScan.UnregisteredTokens(Fixture("unknown-tool.md"), GuideScan.RegisteredNames())
            .ShouldBe(["unknown-tool.md: `not_a_tool`"]);
    }

    [Test]
    public void Guide_ShouldNameNoVendorOrClient()
    {
        var files = GuideScan.GuideFiles();

        files.Count.ShouldBe(11);
        GuideScan.BannedMentions(files).ShouldBeEmpty("Use roles: the strongest model, a fast cheap model, a reviewer from a different model family.");
    }

    [Test]
    public void Guard_WhenGuideNamesAVendor_ShouldFail()
    {
        GuideScan.BannedMentions(Fixture("vendor.md"))
            .ShouldBe(["vendor.md: AskQuestion", "vendor.md: Claude", "vendor.md: Composer", "vendor.md: Gemini", "vendor.md: Task tool", "vendor.md: subagent_type", "vendor.md: ~/.cursor"]);
    }

    [Test]
    public void Guard_WhenGuideNamesTheGuideParts_ShouldPass()
    {
        var files = new Dictionary<string, string> { ["parts.md"] = "Ask for `plan_reviewer` or `code_reviewer`, then `retro`." };

        GuideScan.RegisteredNames().ShouldContain("plan_reviewer");
        GuideScan.UnregisteredTokens(files, GuideScan.RegisteredNames()).ShouldBeEmpty();
    }

    [Test]
    public void Guard_WhenGuideUsesOrdinaryWords_ShouldNotTripTheVendorGuard()
    {
        var plain = new Dictionary<string, string> { ["plain.md"] = "Page with the `cursor` field. A magnum opus, or a task tool of your own." };
        var named = new Dictionary<string, string> { ["named.md"] = "Open it in Cursor." };

        GuideScan.BannedMentions(plain).ShouldBeEmpty();
        GuideScan.BannedMentions(named).ShouldBe(["named.md: Cursor"]);
    }

    private static string Part(PlanGuidePart part) => PlanGuide.Read(part).ReplaceLineEndings("\n");

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        start.ShouldBeGreaterThan(-1, from);
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        end.ShouldBeGreaterThan(-1, to);
        return text[start..end];
    }

    [Test]
    public void Guide_WhenPlanning_ShouldStartWithTheSimplestThing()
    {
        var section = Between(Part(PlanGuidePart.Guide), "## Start with the simplest thing that can possibly work", "## Where state lives");

        section.ShouldContain("a merge to main, and an automatic publish or deploy");
        section.ShouldContain("**Complexity needs a problem you have today.**");
        section.ShouldContain("Keep the tests, security and backups");
        section.ShouldContain("The project's own instructions win where they ask for more");
    }

    [Test]
    public void PlanReviewer_WhenPlanAddsUnneededProcess_ShouldReportIt()
    {
        var reviewer = Part(PlanGuidePart.PlanReviewer);

        Between(reviewer, "\n15. ", "Return your findings").ShouldContain("that no problem of today needs");
    }

    [Test]
    public void Guide_WhenSizingTasks_ShouldCountTheStartingContext()
    {
        var step2 = Between(Part(PlanGuidePart.Guide), "## Step 2", "## Step 3");

        step2.ShouldContain("|---|---|\n| Starting context ");
        step2.ShouldContain("`median_start_k`");
        step2.ShouldContain("(`context_k`) includes the starting context");
        step2.ShouldContain("Write both in the brief");
        step2.ShouldContain("split the task rather than go over 100k; the warning doesn't block");
        step2.ShouldContain("about 60k tokens of work, not counting the starting context");
    }

    [Test]
    public void Guide_WhenProjectUsesTokens_ShouldSetNoStoryOrFeatureEstimate()
    {
        var step4 = Between(Part(PlanGuidePart.Guide), "## Step 4", "## Step 5");

        step4.ShouldContain("`estimate_unit`");
        step4.ShouldContain("In a points project, after applying the plan, give every Story");
        step4.ShouldContain("In a token project, set no estimate on a Story or Feature: it would replace the sum of its tasks.");
    }

    [Test]
    public void Guide_WhenFinishing_ShouldCompareEstimatesWithActuals()
    {
        var step9 = Part(PlanGuidePart.Guide);
        step9 = step9[step9.IndexOf("## Step 9", StringComparison.Ordinal)..];

        step9.ShouldContain("Fill in its Token estimates section.");
        // Before the step that decides what to do with the points, or the point is never decided.
        Between(step9, "\n5. ", "\n6. ").ShouldContain("Log an `improve` point when `plan_status` shows `median_actual_over_estimate` over 1.5 or `tasks_compacted` over 0.");
    }

    [Test]
    public void PlanReviewer_WhenCheckingSizes_ShouldReadTheEstimate()
    {
        var check = Between(Part(PlanGuidePart.PlanReviewer), "\n5. ", "\n6. ");

        check.ShouldContain("read each task's size from its estimate");
        check.ShouldContain("These are findings: over about 100k; over about 60k of work on the critical path, not counting the starting context; an estimate with no starting context in it.");
    }

    [Test]
    public void Report_WhenContextAsked_ShouldAskForAMeasuredNumber()
    {
        var report = Part(PlanGuidePart.Report);

        // The tool stores a number as a guess unless it is told otherwise, and only measured ones count.
        var used = Between(report, "- `context_used_k`", "- `context_start_k`");
        used.ShouldContain("cached input counted once");
        used.ShouldContain("set `context_measured` to true");
        used.ShouldContain("send your best guess and leave `context_measured` out");
        report.ShouldContain("- `context_start_k`: your context at the first model call, measured the same way. Leave out if you can't measure it.\n");
        report.ShouldContain("- `compactions`: how many times your context was compacted, 0 if none. Leave out if you don't know.\n");
    }

    [Test]
    public void Brief_WhenReporting_ShouldAskForTheMeasuredNumber()
    {
        Between(Part(PlanGuidePart.Brief), "## Before reporting", "When you stop work")
            .ShouldContain("Measure your context, as `context_used_k`");
    }

    [Test]
    public void Retro_WhenFilled_ShouldHaveTokenEstimates()
    {
        var section = Between(Part(PlanGuidePart.Retro), "## Token estimates", "## Timeline");

        Part(PlanGuidePart.Retro).IndexOf("## Budget", StringComparison.Ordinal)
            .ShouldBeLessThan(Part(PlanGuidePart.Retro).IndexOf("## Token estimates", StringComparison.Ordinal));
        section.ShouldContain("`plan_status`");
        section.ShouldContain("| Task | Estimate | Actual | Actual ÷ estimate | Starting context | Compactions | Measured? |");
        section.ShouldContain("write \"guess\" or \"unknown\"");
        foreach (var point in new[] { "Overall", "Why the estimates were off", "Starting context", "Change for next time" })
        {
            section.ShouldContain($"- **{point}:**");
        }
    }
}
