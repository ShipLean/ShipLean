using System.Text.RegularExpressions;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Prompts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Demos;

// The demo prompt is a main text and files the agent opens on the way. Nothing in a file is ever filled in, and each names the other by file name.
[TestFixture]
public partial class SprintDemoPromptFilesTests
{
    private static readonly string Template = new BuiltInPrompts().Text(PromptKey.SprintDemo);

    private static readonly IReadOnlyList<PromptFile> Files = new BuiltInPrompts().Files(PromptKey.SprintDemo);

    [Test]
    public void Files_WhenRead_ShouldHoldNoBlank()
    {
        Files.ShouldNotBeEmpty();
        Files.Where(file => file.Text.Contains("{{", StringComparison.Ordinal)).Select(file => file.Name).ShouldBeEmpty();
    }

    [Test]
    public void MainText_WhenRead_ShouldNameEveryFile()
    {
        Files.ShouldNotBeEmpty();
        Files.Where(file => !Template.Contains($"`{file.Name}`", StringComparison.Ordinal)).Select(file => file.Name).ShouldBeEmpty();
    }

    [Test]
    public void Files_WhenRead_ShouldNameOnlyFilesThatExist()
    {
        var names = Files.Select(file => file.Name).ToHashSet(StringComparer.Ordinal);

        var named = Files.Select(file => file.Text).Append(Template).SelectMany(text => MarkdownName().Matches(text)).Select(match => match.Groups[1].Value).ToList();

        named.ShouldNotBeEmpty();
        // script.md and screens.md are files the agent writes, not ones it opens.
        named.Where(name => name is not ("script.md" or "screens.md") && !names.Contains(name)).ShouldBeEmpty();
    }

    [TestCase(DemoPromptChannel.Handover)]
    [TestCase(DemoPromptChannel.Session)]
    public void Render_WhenSplit_ShouldFillEveryBlank(DemoPromptChannel channel)
    {
        var data = new SprintDemoData(
            new SprintDemoSprint("Sprint 24", "Coupons v2", new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 2), true),
            new SprintDemoProject("KEY", "Shop", "https://example.com/shop", "main", "Run the app with make dev."),
            [],
            [],
            new SprintDemoRetroData([], [], [], []),
            [],
            false);
        var upload = new DemoUploadTarget("https://sl.example/api/uploads/demo?token=T", DateTimeOffset.UnixEpoch, 200L * 1024 * 1024, "BAU-7", "Sprint 24");
        var brand = new DemoBrand(true, "<svg/>", null, null, null, true, ":root { }", null);

        var text = new SprintDemoPrompt().Render(data, upload, brand, channel, Template);

        text.ShouldContain("200 MB");
        (text + string.Concat(Files.Select(file => file.Text))).ShouldNotContain("{{");
    }

    [GeneratedRegex("`([A-Za-z0-9._-]+\\.md)`")]
    private static partial Regex MarkdownName();
}
