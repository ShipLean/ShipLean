using System.Text.RegularExpressions;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Features.IssueIntake.Settings;
using ShipLean.Contracts.Prompts;
using ShipLean.WebApi.Features.Mcp.Planning;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class BuiltInPromptsTests
{
    private readonly BuiltInPrompts _prompts = new();

    private static IEnumerable<TestCaseData> GuideParts()
    {
        yield return new TestCaseData(PromptKey.Work, PlanGuidePart.Work);
        yield return new TestCaseData(PromptKey.Design, PlanGuidePart.Design);
        yield return new TestCaseData(PromptKey.Guide, PlanGuidePart.Guide);
        yield return new TestCaseData(PromptKey.PlanReviewer, PlanGuidePart.PlanReviewer);
        yield return new TestCaseData(PromptKey.Lead, PlanGuidePart.Lead);
        yield return new TestCaseData(PromptKey.Brief, PlanGuidePart.Brief);
        yield return new TestCaseData(PromptKey.Report, PlanGuidePart.Report);
        yield return new TestCaseData(PromptKey.CodeReviewer, PlanGuidePart.CodeReviewer);
        yield return new TestCaseData(PromptKey.Fix, PlanGuidePart.Fix);
        yield return new TestCaseData(PromptKey.Retro, PlanGuidePart.Retro);
        yield return new TestCaseData(PromptKey.RetroAnalysis, PlanGuidePart.RetroAnalysis);
    }

    [Test]
    public void All_ShouldListFourteenPromptsInStageOrder()
    {
        _prompts.All.Select(facts => facts.Key).ShouldBe(Enum.GetValues<PromptKey>());
        _prompts.All.Select(facts => facts.Stage).ShouldBe(_prompts.All.Select(facts => facts.Stage).Order());
        _prompts.Stages.Select(stage => stage.Id).ShouldBe(Enum.GetValues<PromptStage>());
        _prompts.All.Count.ShouldBe(14);
        _prompts.BuiltInOnly.Count.ShouldBe(2);
    }

    [TestCaseSource(nameof(GuideParts))]
    public void Text_WhenGuidePart_ShouldEqualPlanGuideRead(PromptKey key, PlanGuidePart part)
    {
        _prompts.Text(key).ShouldBe(PlanGuide.Read(part));
    }

    [Test]
    public void Text_WhenDesign_ShouldEqualTheEmbeddedDesignGuide()
    {
        using var stream = typeof(PlanGuide).Assembly.GetManifestResourceStream("planning-guide/design.md")!;
        using var reader = new StreamReader(stream);

        _prompts.Text(PromptKey.Design).ShouldBe(reader.ReadToEnd());
        _prompts.Text(PromptKey.Design).ShouldContain("Lavish");
        _prompts.Facts(PromptKey.Design).Stage.ShouldBe(PromptStage.Shape);
        _prompts.Facts(PromptKey.Design).File.ShouldBe("design.md");
    }

    [Test]
    public void Text_WhenSprintDemo_ShouldEqualTheEmbeddedTemplate()
    {
        using var stream = typeof(SprintDemoPrompt).Assembly.GetManifestResourceStream("sprint-demo/sprint-demo-prompt.md")!;
        using var reader = new StreamReader(stream);

        _prompts.Text(PromptKey.SprintDemo).ShouldBe(reader.ReadToEnd());
    }

    [Test]
    public void Text_WhenFeatureDemo_ShouldEqualTheEmbeddedTemplate()
    {
        using var stream = typeof(SprintDemoPrompt).Assembly.GetManifestResourceStream("sprint-demo/feature-demo-prompt.md")!;
        using var reader = new StreamReader(stream);

        _prompts.Text(PromptKey.FeatureDemo).ShouldBe(reader.ReadToEnd());
        _prompts.Facts(PromptKey.FeatureDemo).Stage.ShouldBe(PromptStage.FeatureDemo);
        _prompts.Facts(PromptKey.FeatureDemo).File.ShouldBe("feature-demo-prompt.md");
    }

    [Test]
    public void Text_WhenIssueProposal_ShouldEqualTheServedDefault()
    {
        _prompts.Text(PromptKey.IssueProposal).ShouldBe(IssueIntakeSettingsService.DefaultInstructions);
    }

    [Test]
    public void Placeholders_WhenBrief_ShouldMatchPlanPlaceholders()
    {
        _prompts.Facts(PromptKey.Brief).Placeholders.ShouldBe(PlanPlaceholders.Brief);
        _prompts.Facts(PromptKey.Lead).Placeholders.ShouldBe(PlanPlaceholders.Lead);
    }

    [Test]
    public void Placeholders_WhenSprintDemo_ShouldAppearInTheTemplate()
    {
        var facts = _prompts.Facts(PromptKey.SprintDemo);
        var text = _prompts.Text(PromptKey.SprintDemo);

        facts.Placeholders.ShouldNotBeEmpty();
        facts.Placeholders.ShouldAllBe(placeholder => text.Contains(placeholder, StringComparison.Ordinal));
        facts.Placeholders.ShouldBe(Regex.Matches(text, @"\{\{[a-z_]+\}\}").Select(match => match.Value).Distinct().ToList());
        facts.InsertedParts.ShouldBe(["intro", "tools", "models", "level", "ffmpeg", "return", "start"]);
    }

    [Test]
    public void Files_WhenSprintDemo_ShouldBeTheSixEmbeddedFilesInOrder()
    {
        var files = _prompts.Files(PromptKey.SprintDemo);

        files.Select(file => file.Name).ShouldBe(["recording-clips.md", "filming-with-subagents.md", "phone-frames.md", "slides-and-branding.md", "code-and-diagrams.md", "audio-and-assembly.md", "thumbnail.md"]);
        foreach (var file in files)
        {
            using var stream = typeof(SprintDemoPrompt).Assembly.GetManifestResourceStream("sprint-demo/" + file.Name)!;
            using var reader = new StreamReader(stream);
            file.Text.ShouldBe(reader.ReadToEnd());
        }
    }

    [Test]
    public void Files_WhenFeatureDemo_ShouldBeTheSprintDemosFiles()
    {
        _prompts.Files(PromptKey.FeatureDemo).ShouldNotBeEmpty();
        _prompts.Files(PromptKey.FeatureDemo).ShouldBe(_prompts.Files(PromptKey.SprintDemo));
    }

    [Test]
    public void Placeholders_WhenFeatureDemo_ShouldBeTheTemplatesBlanks()
    {
        var facts = _prompts.Facts(PromptKey.FeatureDemo);
        var text = _prompts.Text(PromptKey.FeatureDemo);

        facts.Placeholders.ShouldContain("{{feature_data_json}}");
        facts.Placeholders.ShouldBe(Regex.Matches(text, @"\{\{[a-z_]+\}\}").Select(match => match.Value).Distinct().ToList());
        facts.InsertedParts.ShouldBe(["intro", "tools", "models", "level", "ffmpeg", "return", "start"]);
    }

    [Test]
    public void Files_WhenNotADemo_ShouldBeEmpty()
    {
        _prompts.All.Where(facts => facts.Key is not (PromptKey.SprintDemo or PromptKey.FeatureDemo)).SelectMany(facts => _prompts.Files(facts.Key)).ShouldBeEmpty();
    }

    [Test]
    public void Hash_ShouldBeSha256OfTheText()
    {
        foreach (var facts in _prompts.All)
        {
            _prompts.Hash(facts.Key).ShouldBe(PromptHash.Of(_prompts.Text(facts.Key), _prompts.Files(facts.Key)));
        }
    }

    [Test]
    public void Facts_WhenTheyNameATool_ShouldWrapItInBackticks()
    {
        string[] tools = ["planning_guide", "get_brief", "pick_up", "report_task", "capture_plan", "log_review", "log_retrospective", "set_status", "create_sprint_demo", "create_feature_demo"];
        var bare = new Regex($@"\b({string.Join('|', tools)})\b");
        var code = new Regex("`[^`]*`");

        foreach (var facts in _prompts.All)
        {
            foreach (var text in new[] { facts.WhenRuns, facts.ServedBy, facts.ReadBy, facts.Note ?? "" })
            {
                code.Replace(text, "").ShouldNotMatch(bare.ToString(), $"{facts.Key}: {text}");
                (text.Count(c => c == '`') % 2).ShouldBe(0, $"{facts.Key}: {text}");
            }
        }
    }

    [Test]
    public void Facts_WhenCodeReviewer_ShouldMarkToolsAndPartsAsCode()
    {
        var facts = _prompts.Facts(PromptKey.CodeReviewer);

        facts.WhenRuns.ShouldContain("comments `Review ·` and calls `log_review`.");
        facts.ServedBy.ShouldBe("`planning_guide` part `code_reviewer`");
    }
}
