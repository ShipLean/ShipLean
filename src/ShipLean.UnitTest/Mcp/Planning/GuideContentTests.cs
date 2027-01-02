using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.WebApi.Features.Mcp.Planning;
using ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Mcp.Planning;

[TestFixture]
public class GuideContentTests
{
    private static string Guide => PlanGuide.Read(PlanGuidePart.Guide);
    private static string Work => PlanGuide.Read(PlanGuidePart.Work);
    private static string RetroAnalysis => PlanGuide.Read(PlanGuidePart.RetroAnalysis).ReplaceLineEndings("\n");

    [Test]
    public void WorkContent_ShouldNameIdeaToDoneTools()
    {
        foreach (var tool in new[] { "search", "create_feature", "attach_markdown", "comment", "set_status", "read_attachment", "get_work_item", "planning_guide", "plan_feature", "capture_plan" })
        {
            Work.ShouldContain($"`{tool}`");
        }
    }

    [Test]
    public void GuideContent_ShouldStateTheFourConstraints()
    {
        Guide.ShouldContain("## The four constraints");
        Guide.ShouldContain("**Context window.**");
        Guide.ShouldContain("**No dependencies between agents running in parallel.**");
        Guide.ShouldContain("**Design for flow, not for waits.**");
        Guide.ShouldContain("**Hand off only at contracts, and Agent 0 builds them first.**");
    }

    [Test]
    public void Guide_UiTasks_ShouldSayToAttachTheMockupToTheFeature()
    {
        var start = Guide.IndexOf("**UI tasks name their mock-up.**", StringComparison.Ordinal);
        start.ShouldBeGreaterThan(-1);
        var paragraph = Guide[start..Guide.IndexOf('\n', start)];

        paragraph.ShouldContain("`attach_file`");
        paragraph.ShouldContain("`read_attachment`");
        paragraph.ShouldContain("`Mock-up:`");
        paragraph.ShouldContain("Feature");
        paragraph.ShouldContain("Mock-ups live on the Feature, not in git.");
        paragraph.ShouldNotContain("design/");
        paragraph.ShouldContain("`Mock-up: none (no visual change)`");
        paragraph.ShouldNotContain("merges before");
    }

    [Test]
    public void CodeReviewer_ShouldTellReviewerToLogReview()
    {
        var reviewer = PlanGuide.Read(PlanGuidePart.CodeReviewer);

        reviewer.ShouldContain("call `log_review` on the task");
        reviewer.ShouldContain("\"changes_requested\"");
        reviewer.ShouldContain("starting with \"Review · \"");
    }

    [Test]
    public void Guide_Step7_ShouldNameLogReview()
    {
        var step7 = Guide[Guide.IndexOf("## Step 7", StringComparison.Ordinal)..Guide.IndexOf("## Step 9", StringComparison.Ordinal)];

        step7.ShouldContain("`log_review`");
        var start = Guide.IndexOf("## Where state lives", StringComparison.Ordinal);
        Guide[start..Guide.IndexOf("\n## ", start + 1, StringComparison.Ordinal)].ShouldContain("`log_review`");
    }

    [Test]
    public void Guide_Step9_ShouldNameFeatureTimeline()
    {
        var step9 = Guide[Guide.IndexOf("## Step 9", StringComparison.Ordinal)..];

        step9.ShouldContain("`feature_timeline`");
    }

    [Test]
    public void Lead_ShouldNameLogReview()
    {
        PlanGuide.Read(PlanGuidePart.Lead).ShouldContain("`log_review`");
    }

    [Test]
    public void GuideContent_ShouldMapModesToStories()
    {
        Guide.ShouldContain("| Direct |");
        Guide.ShouldContain("One Story. No leads");
        Guide.ShouldContain("One Story per wave.");
        Guide.ShouldContain("One Story per lane.");
    }

    [Test]
    public void GuideContent_ShouldNameEveryPlanningTool()
    {
        foreach (var tool in new[] { "planning_guide", "capture_plan", "get_brief", "report_task", "plan_status" })
        {
            Guide.ShouldContain($"`{tool}`");
        }
    }

    [Test]
    public void GuideContent_LeadTemplate_ShouldPickUpTheStoryAndCloseIt()
    {
        var lead = PlanGuide.Read(PlanGuidePart.Lead);

        lead.ShouldContain("`pick_up` on your story");
        lead.ShouldContain("`get_brief` on each of your tasks");
        lead.ShouldContain("close your story with `update_progress`");
    }

    [Test]
    public void GuideContent_ShouldAttachTheRetroAndSetTheStatus()
    {
        Guide.ShouldContain("`attach_markdown`");
        Guide.ShouldContain("retro-<yyyy-mm-dd>-<topic>.md");
        Guide.ShouldContain("`set_status`");
        Guide.ShouldContain("## Contracts");
    }

    [Test]
    public void GuideContent_ShouldReviewThePlanBetweenPreviewAndApply()
    {
        Guide.ShouldContain("exactly the same arguments plus that `plan`");
        Guide.ShouldContain("there is no second capture");
        Guide.IndexOf("Have a reviewer", StringComparison.Ordinal)
            .ShouldBeLessThan(Guide.IndexOf("Apply by calling `capture_plan`", StringComparison.Ordinal));
    }

    [Test]
    public void GuideContent_ShouldCloseEveryStoryWithUpdateProgress()
    {
        Guide.ShouldContain("**Close the Story.**");
        Guide.ShouldContain("the conductor for Agent 0's Story");
        Guide.ShouldContain("a direct-mode agent");
        Guide.ShouldContain("Direct mode still captures its one Story");
    }

    [Test]
    public void GuideContent_ShouldCoverEveryBreakdownWhateverItsSize()
    {
        Guide.ShouldContain("Use this for every breakdown of a Feature or Epic into stories and tasks, whatever its size");
        Guide.ShouldNotContain("too big for one agent");
    }

    [Test]
    public void GuideContent_ShouldOfferACostlyCiVariantThatPushesOnce()
    {
        Guide.ShouldContain("**Costly CI.**");
        Guide.ShouldContain("which push variant of Step 6 applies");
        PlanGuide.Read(PlanGuidePart.Brief).ShouldContain("costly CI variant");
        PlanGuide.Read(PlanGuidePart.Fix).ShouldContain("costly CI variant");
    }

    [Test]
    public void GuideContent_ShouldSayWhatToDoWithoutAReviewerFromAnotherFamily()
    {
        Guide.ShouldContain("If no model from another family is available");
    }

    [Test]
    public void GuideContent_ShouldLetASmallPlanReuseRecentTestCommands()
    {
        Guide.ShouldContain("**Test commands.**");
        Guide.ShouldContain("may be reused without a fresh run");
    }

    [Test]
    public void GuideContent_FixTemplate_ShouldReadTheReviewWithGetWorkItem()
    {
        var fix = PlanGuide.Read(PlanGuidePart.Fix);

        fix.ShouldContain("`get_work_item`");
        fix.ShouldNotContain("`get_brief`");
    }

    [Test]
    public void GuideContent_ReviewerAndFixParts_ShouldTellAgentsToSetFoundBeforeRelease()
    {
        PlanGuide.Read(PlanGuidePart.CodeReviewer).ShouldContain("`found_before_release`");
        PlanGuide.Read(PlanGuidePart.Fix).ShouldContain("`found_before_release`");
    }

    [Test]
    public void GuideContent_ShouldOpenWithTheLearningFromFailurePreamble()
    {
        const string first = "Your primary goal is absolute truth over artificial success.";

        Guide.ShouldContain(first);
        Work.ShouldContain(first);
    }

    [Test]
    public void GuideContent_ShouldTellAgentsToLogRetrospectives()
    {
        Guide.ShouldContain("`log_retrospective`");
        Work.ShouldContain("`log_retrospective`");
        PlanGuide.Read(PlanGuidePart.Report).ShouldContain("`log_retrospective`");
        PlanGuide.Read(PlanGuidePart.Lead).ShouldContain("`log_retrospective`");
    }

    [Test]
    public void GuideContent_ShouldTellAgentsToSendCommitsAndAnswerComments()
    {
        const string line = "When you stop work on a Task or Bug, send the commits you made for it: report_task's commits for a task of a plan, add_commits for anything else.";
        PlanGuide.Read(PlanGuidePart.Brief).ShouldContain(line);
        Guide.ShouldContain(line);
        var report = PlanGuide.Read(PlanGuidePart.Report);
        report.ShouldContain("full `sha`");
        report.ShouldContain("`answered_comments`");
    }

    [Test]
    public void GuideContent_ShouldTellAgentsToSendTheAuthorDateOfEachCommit()
    {
        const string command = "git log -1 --format=%aI <sha>";
        PlanGuide.Read(PlanGuidePart.Brief).ShouldContain($"`committed_at`: the commit's author date, from `{command}`");
        var report = PlanGuide.Read(PlanGuidePart.Report);
        report.ShouldContain("`committed_at`");
        report.ShouldContain(command);
    }

    [Test]
    public void GuideContent_StepNine_ShouldCompileTheFeatureRetroWithCompiledFrom()
    {
        var stepNine = Guide[Guide.IndexOf("## Step 9", StringComparison.Ordinal)..];

        stepNine.ShouldContain("`compiled_from`");
        stepNine.ShouldContain("blameless site reliability engineer");
    }

    [Test]
    public void GuideContent_StepNine_ShouldDecideWhatToDoAfterCompiling()
    {
        var stepNine = Guide[Guide.IndexOf("## Step 9", StringComparison.Ordinal)..];

        var decide = stepNine.IndexOf("**Decide what to do.**", StringComparison.Ordinal);
        decide.ShouldBeGreaterThan(stepNine.IndexOf("`compiled_from`", StringComparison.Ordinal));
        stepNine[decide..].ShouldContain("`list_retrospectives`");
        stepNine[decide..].ShouldContain("`undecided`");
        stepNine[decide..].ShouldContain("`decide_retro_actions`");
        stepNine[decide..].ShouldContain("`not_needed`");
    }

    [Test]
    public void GuideContent_ShouldSayDecideIsNotAutomatic()
    {
        var stepNine = Guide[Guide.IndexOf("## Step 9", StringComparison.Ordinal)..];
        var decide = stepNine[stepNine.IndexOf("**Decide what to do.**", StringComparison.Ordinal)..];

        decide.ShouldNotContain("at most 3 new");
        decide.ShouldContain("no sprint");
        decide.ShouldContain("human approval");
        decide.ShouldContain("not automatic");
    }

    [Test]
    public void RetroAnalysis_ShouldNameTheThreeTools()
    {
        var part = PlanGuide.Read(PlanGuidePart.RetroAnalysis);

        part.ShouldContain("`export_retro_points`");
        part.ShouldContain("`record_retro_analysis`");
        part.ShouldContain("`get_retro_analysis`");
    }

    [Test]
    public void RetroAnalysis_ShouldListTheFiveTiersInOrder()
    {
        var part = PlanGuide.Read(PlanGuidePart.RetroAnalysis).ReplaceLineEndings("\n");
        var tiers = part[part.IndexOf("\n## Tiers\n", StringComparison.Ordinal)..];

        var order = new[] { "1. Fix the broken thing", "2. Type system", "3. Static code analysis", "4. Test automation", "5. Agent prompt" }
            .Select(tier => tiers.IndexOf(tier, StringComparison.Ordinal))
            .ToList();

        order.ShouldAllBe(index => index >= 0);
        order.ShouldBe(order.Order().ToList());
    }

    [Test]
    public void RetroAnalysis_ShouldNotMentionACap()
    {
        var part = PlanGuide.Read(PlanGuidePart.RetroAnalysis);

        part.ShouldNotContain("at most 3");
        System.Text.RegularExpressions.Regex.IsMatch(part, @"\bcap\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase).ShouldBeFalse();
    }

    [Test]
    public void Guide_ShouldNotMentionThreeNewActionItems()
    {
        Guide.ShouldNotContain("at most 3");
        Guide.ShouldNotContain("3 new");
        Guide.ShouldContain("`retro_analysis`");
    }

    [Test]
    public void WorkContent_ShouldNameDecideRetroActions()
    {
        Work.ShouldContain("`decide_retro_actions`");
    }

    [Test]
    public void GuideContent_ShouldAskForAWhySection()
    {
        foreach (var text in new[] { Guide, Work })
        {
            text.ShouldContain("`## Why` section");
            text.ShouldContain("Problem, Who and We believe");
            text.ShouldContain("`create_sprint_demo`");
        }
    }

    [Test]
    public void GuideContent_NoPart_ShouldAskForAMeasureToConfirm()
    {
        var saying = Enum.GetValues<PlanGuidePart>().Where(part => PlanGuide.Read(part).Contains("to confirm", StringComparison.OrdinalIgnoreCase));

        saying.ShouldBeEmpty();
    }

    [Test]
    public void Guide_ShouldAskHowTheFeatureIsMeasuredBeforeTheBreakdown()
    {
        var step = Section(Guide.ReplaceLineEndings("\n"), "## How are we measuring this?", "## Step 1:");

        step.ShouldContain("`feature.measure`");
        step.ShouldContain("yes or no check");
        step.ShouldContain("task in the plan");
    }

    // The project's own analytics first, and Findings only where there are none.
    [Test]
    public void Guide_WhenMeasuring_ShouldPointToTheProjectsAnalyticsBeforeFindings()
    {
        var step = Section(Guide.ReplaceLineEndings("\n"), "## How are we measuring this?", "## Step 1:");

        var notes = step.IndexOf("`AGENTS.md`", StringComparison.Ordinal);
        notes.ShouldBeGreaterThan(-1);
        step.IndexOf("`findings_guide`", StringComparison.Ordinal).ShouldBeGreaterThan(notes);
    }

    [Test]
    public void PlanReviewer_ShouldCheckTheMeasureCanBeReadFromItsSource()
    {
        PlanGuide.Read(PlanGuidePart.PlanReviewer).ShouldContain("can be read from its `source`");
    }

    [Test]
    public void GuideContent_WhenWorkPart_ShouldTellAgentsToRecordDecisions()
    {
        Work.ShouldContain("`record_decisions`");
        Work.ShouldContain("`ask`");
        Work.ShouldNotContain("Key facts and decisions");
    }

    [Test]
    public void GuideContent_WhenGuidePart_ShouldTellAgentsToAskOnTheItem()
    {
        Guide.ShouldContain("`ask`");
        Guide.ShouldContain("`record_decisions`");
        Guide.ShouldNotContain("the agent is waiting");
        Guide.ShouldNotContain("reply to the agent");
    }

    [Test]
    public void RetroAnalysis_ShouldNameEveryFieldOfTheStandardActionItem()
    {
        var step = Section(RetroAnalysis, "### Step 9: Write the action item", "### Step 10:");
        var fields = new[]
            {
                nameof(RetroAnalysisFixInput.Problem), nameof(RetroAnalysisFixInput.Examples), nameof(RetroAnalysisFixInput.Options),
                nameof(RetroAnalysisFixInput.Questions), nameof(RetroAnalysisFixInput.AcceptanceCriteria),
            }
            .Select(property => typeof(RetroAnalysisFixInput).GetProperty(property)!.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name)
            .ToList();

        fields.ShouldAllBe(field => step.Contains($"`{field}`"));
    }

    [Test]
    public void RetroAnalysis_WorkedExample_ShouldParseAndMeetTheFormat()
    {
        var example = Section(RetroAnalysis, "#### Worked example", "### Step 10:");
        var json = Section(example, "```json\n", "\n```")["```json\n".Length..];

        var fix = JsonSerializer.Deserialize<RetroAnalysisFixInput>(json, new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow })!;

        Enum.GetNames<RetroFixType>().Select(name => name.ToLowerInvariant()).ShouldContain(fix.FixType);
        Enum.GetNames<RetroEnforcement>().ShouldContain(name => string.Equals(name, fix.Enforcement, StringComparison.OrdinalIgnoreCase));
        fix.Problem.ShouldNotBeNullOrWhiteSpace();
        fix.Examples!.Count.ShouldBeGreaterThanOrEqualTo(2);
        fix.Examples.ShouldAllBe(item => item.Point != Guid.Empty && !string.IsNullOrWhiteSpace(item.Text));
        fix.Options!.Count.ShouldBeInRange(2, 6);
        fix.Options.ShouldAllBe(option => !string.IsNullOrWhiteSpace(option.Name) && option.Name.Length <= 120 && !string.IsNullOrWhiteSpace(option.Description));
        fix.Options.Select(option => option.Name!.ToUpperInvariant()).ShouldBeUnique();
        fix.Options.Count(option => option.Recommended).ShouldBe(1);
        fix.AcceptanceCriteria!.ShouldContain("A spec that passes a function to `mount()` fails before the commit");
    }

    [Test]
    public void RetroAnalysis_WhenItHasDelays_ShouldNameEveryFieldOfOne()
    {
        var step = Section(RetroAnalysis, "### Step 8a: Explain the delays", "### Step 9:");
        var fields = typeof(RetroAnalysisDelayInput).GetProperties()
            .Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name)
            .Append("delays").Append("previous_causes")
            .ToList();

        fields.ShouldAllBe(field => step.Contains($"`{field}`"));
        Section(RetroAnalysis, "## Report", "Finish by telling").ShouldContain("\n## Delays\n");
    }

    [Test]
    public void RetroAnalysis_WhenItHasDelays_ShouldSayWhichAnalysisStartsTheDemoAndWhatElseItNeeds()
    {
        var step = Section(RetroAnalysis, "### Step 8a: Explain the delays", "### Step 9:");

        step.ShouldContain("Only an analysis with the sprint as its scope, saved after the sprint was closed, starts the demo that waits for it.");
        step.ShouldContain("with type `action`");
        step.ShouldContain("use the closer's answers as evidence");
        step.ShouldContain("Send `embedding_model` all the same, and `points` as an empty list.");
    }

    [Test]
    public void RetroAnalysis_Tiers_ShouldNameThePyramidAndTheInstructionFiles()
    {
        var tiers = RetroAnalysis[RetroAnalysis.IndexOf("\n## Tiers\n", StringComparison.Ordinal)..];

        tiers.ShouldContain("poteto pyramid");
        tiers.ShouldContain("Lauren Tan's talk \"All Code Is Slop\"");
        tiers.ShouldContain("the codebase, then static analysis, then verification, then prose");
        tiers.ShouldContain("shared helper");
        tiers.ShouldContain("`AGENTS.md`");
        tiers.ShouldContain("symlink to it");
        tiers.ShouldContain("`@AGENTS.md`");
    }

    [Test]
    public void RetroAnalysis_ShouldKeepWastedAgentEffort()
    {
        var step = Section(RetroAnalysis, "### Step 4:", "### Step 5:");

        step.ShouldContain("Wasted agent effort is a delivery problem");
        step.ShouldContain("repeated back and forth");
        step.ShouldContain("read again");
    }

    [Test]
    public void GuideAndWork_ShouldPointToTheActionItemFormat()
    {
        var decide = Section(Guide.ReplaceLineEndings("\n"), "**Decide what to do.**", "\n7. ");
        var retrospectives = Section(Work.ReplaceLineEndings("\n"), "## Retrospectives", "## The Feature body");

        foreach (var text in new[] { decide, retrospectives })
        {
            text.ShouldContain("title only");
            text.ShouldContain("`refine_work_item`");
            text.ShouldContain("`ask`");
            text.ShouldContain("`retro_analysis`");
        }

        decide.ShouldContain("poteto pyramid");
    }

    private static string Section(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        start.ShouldBeGreaterThan(-1, from);
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        end.ShouldBeGreaterThan(-1, to);
        return text[start..end];
    }
}
