using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Client;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Prompts;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.AcceptanceTests.Lanes.Prompts;

// SHIP-3102: files under a prompt, end to end. The class shares one database, so each test has its own prompt: brief for adding a file, work for going
// back, sprintDemo for the built-in update, fix for the save by someone else, guide for the agent's read and lead for the agent's save.
[TestFixture]
public partial class PromptFilesJourneyTests : SeededAcceptanceTest
{
    private const string Project = "SHIP";
    private static readonly IReadOnlySet<string> Scopes = new HashSet<string> { "shiplean:read", "shiplean:write", "shiplean:plan" };

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenAddingAFileAndSaving_ShouldLetAMemberReadIt()
    {
        const string Line = "Pause on the result for two seconds.";
        var prompts = new PromptsAdminPage(Page);
        await prompts.OpenAsync(Project, "brief");
        await prompts.OpenEditorAsync();
        await prompts.AppendLineAsync("Before you record, read `clips.md`.");
        await prompts.AddFileAsync("clips.md", Line);
        await prompts.SaveWithNoteAsync("Clips in a file");
        await Expect(prompts.DetailChip).ToContainTextAsync("Custom v1");

        await using var context = await PromptsMemberPage.SignInAsMemberAsync(Page, BaseUrl);
        var member = new PromptsMemberPage(await context.NewPageAsync());
        await member.OpenAsync(Project, "brief");
        await Expect(member.ReadOnlyNote).ToBeVisibleAsync();
        await Expect(member.FileNames).ToHaveTextAsync(["clips.md"]);
        await member.FileToggle("clips.md").ClickAsync();
        await Expect(member.FileBody).ToContainTextAsync(Line);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenUsingAnEarlierVersionWithNoFilesAndBack_ShouldGetTheFilesBack()
    {
        const string Line = "print('stage')";
        await Version(PromptKey.Work).WithNumber(1).WithText("# Work\n\nNo files yet.").WithNote("No files").InsertAsync(ConnectionString);
        await Version(PromptKey.Work).WithNumber(2).WithText("# Work\n\nRun `stage.py`.").WithNote("A script")
            .WithFiles(new PromptFile("stage.py", Line + "\n")).InUse().InsertAsync(ConnectionString);
        var prompts = new PromptsAdminPage(Page);
        await prompts.OpenAsync(Project, "work");
        await Expect(prompts.FileNames).ToHaveTextAsync(["stage.py"]);

        await prompts.UseVersionAsync(1);
        await prompts.TabSource.ClickAsync();
        await Expect(prompts.FileRows).ToHaveCountAsync(0);

        await prompts.UseVersionAsync(2);
        await prompts.TabSource.ClickAsync();
        await Expect(prompts.FileNames).ToHaveTextAsync(["stage.py"]);
        await prompts.OpenFileAsync("stage.py");
        await Expect(prompts.FileBody).ToContainTextAsync(Line);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenAnUpdateNeedsThem_ShouldChooseAndSave()
    {
        const string Changed = "phone-frames.md";
        const string Gone = "old-notes.md";
        const string Mine = "team-notes.md";
        const string MyWords = "Team notes, as this project words them.";
        var builtIns = new BuiltInPrompts();
        var text = builtIns.Text(PromptKey.SprintDemo).Replace("\r\n", "\n", StringComparison.Ordinal);
        var files = builtIns.Files(PromptKey.SprintDemo);
        // The older built-in the project started from had other words in one file, and two files today's built-in dropped. The project removed the
        // first and changed the other two, so the update can't choose any of them.
        await Version(PromptKey.SprintDemo).WithNumber(1)
            .WithText(text.TrimEnd('\n') + "\n\nProject rule: keep it short.\n")
            .WithBuiltInText(text)
            .WithBuiltInFiles([.. files.Select(f => f.Name == Changed ? new PromptFile(Changed, "Older frame rules.\n") : f), new PromptFile(Gone, "Old notes.\n"), new PromptFile(Mine, "Team notes.\n")])
            .WithFiles([.. files.Where(f => f.Name != Changed), new PromptFile(Gone, "Old notes, as this project words them.\n"), new PromptFile(Mine, MyWords + "\n")])
            .InUse().InsertAsync(ConnectionString);
        var prompts = new PromptsAdminPage(Page);
        await prompts.OpenAsync(Project, "sprintDemo");
        await prompts.UpdateReview.ClickAsync();
        await Expect(prompts.UpdateApply).ToHaveCountAsync(0);
        await prompts.UpdateApplyEdit.ClickAsync();

        await Expect(prompts.FileNeedsYou).ToHaveCountAsync(3);
        await prompts.EditorNote.FillAsync("Took the built-in's frames");
        await Expect(prompts.Save).ToBeDisabledAsync();
        await prompts.KeepFileAsync(Changed);
        await prompts.RemoveFileAsync(Gone);
        await prompts.KeepFileAsync(Mine);
        await Expect(prompts.FileNeedsYou).ToHaveCountAsync(0);
        await prompts.SaveWithNoteAsync("Took the built-in's frames");

        await Expect(prompts.DetailChip).ToContainTextAsync("Custom v2");
        await Expect(prompts.UpdateBanner).ToBeHiddenAsync();
        await Expect(prompts.FileRows).ToHaveCountAsync(files.Count + 1);
        await Expect(prompts.FileRow(Gone)).ToHaveCountAsync(0);
        await prompts.OpenFileAsync(Changed);
        var kept = files.Single(f => f.Name == Changed).Text.Split('\n').First(l => l.Length > 0 && char.IsLetter(l[0]));
        await Expect(prompts.FileBody).ToContainTextAsync(kept);
        await prompts.OpenFileAsync(Mine);
        await Expect(prompts.FileBody).ToContainTextAsync(MyWords);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenSomeoneSavedFirst_ShouldKeepTheDraft()
    {
        const string Rule = "Project rule: write the failing test first.";
        var prompts = new PromptsAdminPage(Page);
        await prompts.OpenAsync(Project, "fix");
        await prompts.OpenEditorAsync();
        await prompts.AppendLineAsync(Rule);
        await prompts.AddFileAsync("repro.md", "Steps to reproduce.");
        await prompts.EditorNote.FillAsync("My rule");

        await Version(PromptKey.Fix).WithNumber(1).WithText("Someone else's wording.\n").WithNote("Theirs").InUse().InsertAsync(ConnectionString);
        var refused = await Page.RunAndWaitForResponseAsync(
            () => prompts.Save.ClickAsync(),
            r => r.Url.EndsWith("/versions", StringComparison.Ordinal) && r.Request.Method == "POST");

        refused.Status.ShouldBe(409, await refused.TextAsync());
        await Expect(prompts.SaveError).ToBeVisibleAsync();
        await Expect(prompts.EditorText).ToHaveValueAsync(new Regex(Regex.Escape(Rule)));
        await Expect(prompts.EditorNote).ToHaveValueAsync("My rule");
        await Expect(prompts.FileRows).ToHaveCountAsync(1);
        await Expect(prompts.FileBody).ToContainTextAsync("Steps to reproduce.");
        await using var mcp = await ConnectAsync();
        var read = await CallAsync(mcp, "prompts", new() { ["project"] = Project, ["prompt"] = "fix" });
        read.GetProperty("versions").GetArrayLength().ShouldBe(1);
        read.GetProperty("text").GetString().ShouldBe("Someone else's wording.\n");
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task Agent_WhenOpeningAFileNamedInItsPrompt_ShouldGetItsText()
    {
        const string Body = "# Checks\n\nRun the linter before you hand in.\n";
        await Version(PromptKey.Guide).WithNumber(1).WithText("# Guide\n\nBefore you hand in, read `checks.md`.\n")
            .WithFiles(new PromptFile("checks.md", Body)).InUse().InsertAsync(ConnectionString);
        var token = await Host.IssueAgentToken(TestUser.Joel);
        var served = await PromptsAdminPage.ServedGuideAsync(new Uri($"{BaseUrl}/mcp"), token, Project);

        var list = served[served.LastIndexOf("## Files", StringComparison.Ordinal)..];
        var given = GivenBy().Match(list);
        given.Success.ShouldBeTrue(list);
        var name = ListedName().Match(list).Groups["name"].Value;
        name.ShouldBe("checks.md");

        await using var mcp = await ConnectAsync();
        var file = await CallAsync(mcp, "prompt_file", new()
        {
            ["project"] = given.Groups["project"].Value,
            ["prompt"] = given.Groups["prompt"].Value,
            ["version"] = given.Groups["version"].Value,
            ["name"] = name,
        });
        file.GetProperty("text").GetString().ShouldBe(Body);
        file.GetProperty("version").GetString().ShouldBe("v1");
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenAnAgentSavesWithoutNamingFiles_ShouldStillSeeThem()
    {
        const string Line = "Check the diff twice.";
        await Version(PromptKey.Lead).WithNumber(1).WithText("# Lead\n\nRead `review.md` before you merge.\n")
            .WithFiles(new PromptFile("review.md", Line + "\n")).InUse().InsertAsync(ConnectionString);
        await using var mcp = await ConnectAsync();
        var arguments = new Dictionary<string, object?>
        {
            ["project"] = Project, ["prompt"] = "lead", ["text"] = "# Lead\n\nRead `review.md` before every merge.\n", ["note"] = "Every merge",
            ["based_on"] = 1,
        };
        var preview = await CallAsync(mcp, "save_prompt", arguments);
        arguments["plan"] = preview.GetProperty("plan").GetString();
        (await CallAsync(mcp, "save_prompt", arguments)).GetProperty("version").GetInt32().ShouldBe(2);

        var prompts = new PromptsAdminPage(Page);
        await prompts.OpenAsync(Project, "lead");
        await Expect(prompts.DetailChip).ToContainTextAsync("Custom v2");
        await Expect(prompts.FileNames).ToHaveTextAsync(["review.md"]);
        await prompts.OpenFileAsync("review.md");
        await Expect(prompts.FileBody).ToContainTextAsync(Line);
    }

    private static PromptVersionBuilder Version(PromptKey key) => new PromptVersionBuilder(SeedIds.Projects.Ship, key).WithCreatedBy(SeedIds.Users.Joel);

    [GeneratedRegex("project `(?<project>[^`]+)`, prompt `(?<prompt>[^`]+)`, version `(?<version>[^`]+)`")]
    private static partial Regex GivenBy();

    [GeneratedRegex(@"^- `(?<name>[^`]+)` \(", RegexOptions.Multiline)]
    private static partial Regex ListedName();

    private async Task<McpClient> ConnectAsync()
    {
        var token = await Host.IssueAgentToken(TestUser.Joel, Scopes, "Prompt Scribe");
        return await McpTestClient.ConnectAsync(new Uri($"{BaseUrl}/mcp"), token);
    }

    private static async Task<JsonElement> CallAsync(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        result.StructuredContent.ShouldNotBeNull();
        result.IsError.ShouldNotBe(true, result.StructuredContent.Value.ToString());
        return result.StructuredContent.Value;
    }
}
