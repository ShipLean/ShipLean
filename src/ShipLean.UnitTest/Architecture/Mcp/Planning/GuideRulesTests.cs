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
    public void Guide_WhenSizingTasks_ShouldCountTheStartingContext()
    {
        var step2 = Between(Part(PlanGuidePart.Guide), "## Step 2", "## Step 3");

        step2.ShouldContain("|---|---|\n| Starting context (system prompt, tools, skills, instruction files, memory) | measure it, or use the median starting context of the project's last plan |");
        step2.ShouldContain("The estimate includes the starting context.");
        step2.ShouldContain("A task's `context_k` is its estimate. In a token project the tasks add up to the Story and the Feature.");
        step2.ShouldContain("`capture_plan` warns when a task's budget is below what finished tasks of the same role in this project used; raise it or split the task.");
        step2.ShouldContain("about 60k tokens of work, not counting the starting context");
    }

    [Test]
    public void Guide_WhenProjectUsesTokens_ShouldSetNoStoryOrFeatureEstimate()
    {
        var step4 = Between(Part(PlanGuidePart.Guide), "## Step 4", "## Step 5");

        step4.ShouldContain("In a project that estimates in points, after applying the plan, give every Story");
        step4.ShouldContain("In a token project, set no estimate on a Story or Feature: it would replace the sum of its tasks.");
    }

    [Test]
    public void Guide_WhenFinishing_ShouldCompareEstimatesWithActuals()
    {
        var step9 = Part(PlanGuidePart.Guide);
        step9 = step9[step9.IndexOf("## Step 9", StringComparison.Ordinal)..];

        step9.ShouldContain("Fill in its Token estimates section.");
        step9.ShouldContain("Log an `improve` point when the median task used over 1.5 times its estimate, or any agent compacted.");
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

        report.ShouldContain("- `context_used_k`: the largest your context got, in thousands of tokens. Measure it, don't guess: if your tool keeps a transcript with token usage, take the largest input + cached input + output of any one model call. If you can't measure it, send your best guess and set `context_measured` to false.\n");
        report.ShouldContain("- `context_start_k`: your context at the first model call, measured the same way. Leave out if you can't measure it.\n");
        report.ShouldContain("- `compactions`: how many times your context was compacted, 0 if none. Leave out if you don't know.\n");
    }

    [Test]
    public void Brief_WhenReporting_ShouldAskForTheMeasuredNumber()
    {
        Between(Part(PlanGuidePart.Brief), "## Before reporting", "When you stop work")
            .ShouldContain("Measure your context. Report the measured number, not a guess.");
    }

    [Test]
    public void Retro_WhenFilled_ShouldHaveTokenEstimates()
    {
        var section = Between(Part(PlanGuidePart.Retro), "## Token estimates", "## Timeline");

        Part(PlanGuidePart.Retro).IndexOf("## Budget", StringComparison.Ordinal)
            .ShouldBeLessThan(Part(PlanGuidePart.Retro).IndexOf("## Token estimates", StringComparison.Ordinal));
        section.ShouldContain("`plan_status`");
        section.ShouldContain("| Task | Estimate | Actual | Actual ÷ estimate | Starting context | Compactions | Measured? |");
        section.ShouldContain("Never fill in a number you don't have.");
        foreach (var point in new[] { "Overall", "Why the estimates were off", "Starting context", "Change for next time" })
        {
            section.ShouldContain($"- **{point}:**");
        }
    }
}
