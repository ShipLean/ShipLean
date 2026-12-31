using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Contracts;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Prompts;

// What the prompts page, its history and "What the agent gets" say about a prompt's files and its update. The built-ins of Brief, Retro,
// IssueProposal, Design and the two demos come with one file; those of Lead, Fix and Report have a changed text and none.
[TestFixture]
public class PromptFileReadsTests : ApiFixture
{
    private const string ListNote = "Only this list goes with the prompt. The agent opens each file by its name.";
    private const string TextNote = "The files\u2019 text goes with the prompt.";
    private const string DemoNote = "Your own agent gets this list. A demo ShipLean starts gets the files\u2019 text until its relay can open them.";
    private const string OldText = "a\nb\nc\n";
    private static readonly PromptFile Shipped = new("shipped.md", "Comes with ShipLean.\n");
    private static readonly PromptFile Clips = new("recording-clips.md", "Record it.\n");
    private static readonly PromptFile Stage = new("stage.py", "print(1)\n");
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IBuiltInPrompts>();
        services.AddSingleton<IBuiltInPrompts>(_ => new ChangedBuiltInPrompts(
            new BuiltInPrompts(),
            new Dictionary<PromptKey, string>
            {
                [PromptKey.Lead] = OldText + new string('y', 40_000) + "\n",
                [PromptKey.Fix] = OldText + "d\n",
                [PromptKey.Report] = OldText + "d\n",
            },
            new[] { PromptKey.Brief, PromptKey.Retro, PromptKey.IssueProposal, PromptKey.Design, PromptKey.SprintDemo, PromptKey.FeatureDemo }
                .ToDictionary(key => key, IReadOnlyList<PromptFile> (_) => [Shipped])));
    };

    private async Task<Guid> ArrangeProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin))).Id;
    }

    // A custom version in use from before the release: the built-in it started from had no files.
    private async Task SeedBeforeFilesAsync(Guid project, params PromptFile[] files)
        => await new PromptVersionBuilder(project, PromptKey.Brief).WithText("Mine.").WithFiles(files).WithBuiltInFiles()
            .WithCreatedBy(SeedIds.Users.Joel).InUse().InsertAsync(ConnectionString);

    // A custom version in use over an older built-in text, with no files on either side.
    private async Task<PromptUpdateDto> UpdateOfAsync(PromptKey key, string mine)
    {
        var project = await ArrangeProjectAsync();
        await new PromptVersionBuilder(project, key).WithText(mine).WithBuiltInText(OldText).InUse().InsertAsync(ConnectionString);
        return (await PromptAsync(project, key)).Update!;
    }

    private async Task<T> ReadAsync<T>(string route)
    {
        using var response = await Api.GetAsync(route);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<T>(body, Wire)!;
    }

    private async Task<PromptDto> PromptAsync(Guid project, PromptKey key)
        => (await ReadAsync<PromptsPageDto>($"api/projects/{project}/prompts")).Stages.SelectMany(stage => stage.Prompts).Single(prompt => prompt.Key == key);

    private async Task<IReadOnlyList<PromptVersionDto>> HistoryAsync(Guid project, string prompt)
        => (await ReadAsync<PromptHistoryDto>($"api/projects/{project}/prompts/{prompt}/history")).Versions;

    private async Task<PromptAssembledDto> AssembledAsync(Guid project, string prompt)
        => await ReadAsync<PromptAssembledDto>($"api/projects/{project}/prompts/{prompt}/assembled?agent=claude-code");

    private async Task PostAsync(string route, object? body = null)
    {
        using var response = await Api.PostJsonAsync(route, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static List<PromptFile> Of(IReadOnlyList<PromptFileDto> files) => [.. files.Select(file => new PromptFile(file.Name, file.Text))];

    [Test]
    public async Task Page_WhenTheBuiltInGainedFiles_ShouldOfferThemToACustomVersion()
    {
        var project = await ArrangeProjectAsync();
        await SeedBeforeFilesAsync(project);

        var prompt = await PromptAsync(project, PromptKey.Brief);

        prompt.Status.ShouldBe(PromptStatus.BuiltInUpdated);
        prompt.Custom!.BaseFiles.ShouldBeEmpty();
        var update = prompt.Update!;
        update.FileChanges.Select(change => (change.Name, change.Change, change.Added, change.NeedsYou))
            .ShouldBe([("shipped.md", PromptFileChange.Added, 1, null)]);
        Of(update.MergedFiles).ShouldBe([Shipped]);
        update.AppliesCleanly.ShouldBeTrue();
        update.MergedProblem.ShouldBeNull();
    }

    [Test]
    public async Task Page_WhenAFileNeedsYou_ShouldNotApplyCleanly()
    {
        var project = await ArrangeProjectAsync();
        await SeedBeforeFilesAsync(project, Shipped with { Text = "My own words.\n" });

        var update = (await PromptAsync(project, PromptKey.Brief)).Update!;

        update.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBe(PromptFileNeedsYou.BothChanged);
        update.TextAppliesCleanly.ShouldBeTrue();
        update.AppliesCleanly.ShouldBeFalse();
    }

    [Test]
    public async Task Page_WhenTheMergeHasTooManyFiles_ShouldSayWhy()
    {
        var project = await ArrangeProjectAsync();
        await SeedBeforeFilesAsync(project, [.. Enumerable.Range(1, 20).Select(number => new PromptFile($"own-{number}.md", "Mine.\n"))]);

        var update = (await PromptAsync(project, PromptKey.Brief)).Update!;

        update.MergedProblem.ShouldBe("A prompt has at most 20 files.");
        update.MergedFiles.Count.ShouldBe(21);
        update.TextAppliesCleanly.ShouldBeTrue();
        update.AppliesCleanly.ShouldBeFalse();
    }

    [Test]
    public async Task Page_WhenTheMergedTextIsOverTheLimit_ShouldSayWhy()
    {
        var update = await UpdateOfAsync(PromptKey.Lead, new string('x', 40_000) + "\n" + OldText);

        update.TextAppliesCleanly.ShouldBeTrue();
        update.MergedProblem.ShouldBe("The prompt text is at most 64 KB.");
        update.AppliesCleanly.ShouldBeFalse();
    }

    [Test]
    public async Task Page_WhenTheMergedTextLeavesASectionOpen_ShouldSayWhy()
    {
        var update = await UpdateOfAsync(PromptKey.Fix, "<cursor>\n" + OldText);

        update.TextAppliesCleanly.ShouldBeTrue();
        update.MergedProblem.ShouldBe("Line 1: <cursor> is never closed.");
        update.AppliesCleanly.ShouldBeFalse();
    }

    [Test]
    public async Task Page_WhenTheTextDoesNotMergeCleanly_ShouldLeaveItToThePerson()
    {
        var update = await UpdateOfAsync(PromptKey.Fix, "<cursor>\n" + OldText + "mine\n");

        update.TextAppliesCleanly.ShouldBeFalse();
        update.MergedProblem.ShouldBeNull();
    }

    [Test]
    public async Task Page_WhenAPromptWithoutFilesHasANormalUpdate_ShouldApplyCleanly()
    {
        var update = await UpdateOfAsync(PromptKey.Report, "A\nb\nc\n");

        (update.MergedText, update.AppliesCleanly, update.TextAppliesCleanly, update.MergedProblem).ShouldBe(("A\nb\nc\nd\n", true, true, null));
        update.FileChanges.ShouldBeEmpty();
        update.MergedFiles.ShouldBeEmpty();
    }

    [Test]
    public async Task Page_WhenTheVersionChangedFiles_ShouldListYourChanges()
    {
        var project = await ArrangeProjectAsync();
        await new PromptVersionBuilder(project, PromptKey.Brief).WithText("Mine.").WithFiles(Clips).WithBuiltInFiles(Shipped).InUse().InsertAsync(ConnectionString);

        var prompt = await PromptAsync(project, PromptKey.Brief);

        prompt.YourFileChanges.Select(change => (change.Name, change.Change))
            .ShouldBe([("recording-clips.md", PromptFileChange.Added), ("shipped.md", PromptFileChange.Removed)]);
    }

    [Test]
    public async Task Page_WhenAMarkdownFileHasABrokenSection_ShouldCountIt()
    {
        var project = await ArrangeProjectAsync();
        await new PromptVersionBuilder(project, PromptKey.Brief).WithText("<cursor>")
            .WithFiles(new PromptFile("a.md", "<cursor>\n"), new PromptFile("b.py", "<cursor>\n")).InUse().InsertAsync(ConnectionString);

        var prompt = await PromptAsync(project, PromptKey.Brief);

        prompt.SectionErrors.ShouldBe(2);
    }

    [Test]
    public async Task Page_WhenTheUpdateWasApplied_ShouldNotOfferItAgain()
    {
        var project = await ArrangeProjectAsync();
        await SeedBeforeFilesAsync(project);
        var shown = await PromptAsync(project, PromptKey.Brief);

        await PostAsync($"api/projects/{project}/prompts/brief/versions", new
        {
            text = shown.Update!.MergedText, note = "Applied.", source = "builtInUpdate",
            files = shown.Update.MergedFiles.Select(file => new PromptFile(file.Name, file.Text)), basedOn = shown.InUseRef, builtIn = shown.BuiltInRef,
        });

        var prompt = await PromptAsync(project, PromptKey.Brief);
        prompt.Status.ShouldBe(PromptStatus.Custom);
        prompt.Update.ShouldBeNull();
        Of(prompt.Custom!.Files).ShouldBe([Shipped]);
    }

    [Test]
    public async Task Page_WhenMineWasKept_ShouldHideTheUpdate()
    {
        var project = await ArrangeProjectAsync();
        await SeedBeforeFilesAsync(project, Clips);

        await PostAsync($"api/projects/{project}/prompts/brief/update/keep");

        var prompt = await PromptAsync(project, PromptKey.Brief);
        prompt.Status.ShouldBe(PromptStatus.Custom);
        prompt.Update.ShouldBeNull();
        Of(prompt.Custom!.Files).ShouldBe([Clips]);
    }

    [Test]
    public async Task History_WhenAnEarlierVersionIsUsedAgain_ShouldKeepItsLabel()
    {
        var project = await ArrangeProjectAsync();
        var route = $"api/projects/{project}/prompts/guide/versions";
        await PostAsync(route, new { text = "One.", note = "A change.", source = "editor", files = new[] { Clips } });
        await PostAsync(route, new { text = "Two.", note = "A change.", source = "editor", files = new[] { Stage } });
        await PostAsync(route, new { text = "Three.", note = "A change.", source = "editor" });

        await PostAsync($"{route}/2/use");

        var versions = await HistoryAsync(project, "guide");
        versions.Select(version => (version.Number, version.InUse, version.FilesLabel)).ShouldBe(
        [
            (3, false, string.Empty),
            (2, true, "stage.py added, recording-clips.md removed"),
            (1, false, "recording-clips.md added"),
        ]);
    }

    [Test]
    public async Task Assembled_WhenThereAreNoFiles_ShouldEqualToday()
    {
        var project = await ArrangeProjectAsync();

        var assembled = await AssembledAsync(project, "guide");

        assembled.Layers.ShouldNotContain(layer => layer.Kind == PromptLayerKind.Files);
        assembled.Text.ShouldBe(Application.Features.Prompts.Sections.AgentSections.Filter(new BuiltInPrompts().Text(PromptKey.Guide), "claude-code"));
    }

    [Test]
    public async Task Assembled_WhenTheAgentHasTheTool_ShouldListTheFilesAfterTheText()
    {
        var project = await ArrangeProjectAsync();
        await using var database = await OpenDatabaseAsync();
        var projectKey = await Dapper.SqlMapper.QuerySingleAsync<string>(database, "SELECT key FROM project WHERE id = @project", new { project });
        await new PromptVersionBuilder(project, PromptKey.Brief).WithText("Mine.\n").WithFiles(Clips, Stage).InUse().InsertAsync(ConnectionString);
        var list = PromptFilesBlock.List(projectKey, PromptKey.Brief, PromptVersionRef.OfVersion(1), null, null, [Clips, Stage]);

        var assembled = await AssembledAsync(project, "brief");

        var layer = assembled.Layers.Single(layer => layer.Kind == PromptLayerKind.Files);
        (layer.Title, layer.Note, layer.Text).ShouldBe(("Files, 2", ListNote, list));
        assembled.Layers.Select(l => l.Kind).ToList().IndexOf(PromptLayerKind.Files).ShouldBe(3);
        assembled.Text.ShouldBe($"Mine.\n\n{list}");
    }

    [TestCase("issueProposal")]
    [TestCase("design")]
    public async Task Assembled_WhenTheAgentHasNoTools_ShouldCarryTheFilesText(string wire)
    {
        var project = await ArrangeProjectAsync();
        var inline = PromptFilesBlock.Inline([Shipped], "claude-code");

        var assembled = await AssembledAsync(project, wire);

        var layer = assembled.Layers.Single(layer => layer.Kind == PromptLayerKind.Files);
        (layer.Title, layer.Note, layer.Text).ShouldBe(("Files, 1", TextNote, inline));
        assembled.Text.ShouldEndWith($"\n\n{inline}");
    }

    [TestCase("sprintDemo", PromptKey.SprintDemo)]
    [TestCase("featureDemo", PromptKey.FeatureDemo)]
    public async Task Assembled_WhenItIsTheDemoPrompt_ShouldListTheFilesAndSayWhoGetsTheirText(string wire, PromptKey key)
    {
        var project = await ArrangeProjectAsync();

        var assembled = await AssembledAsync(project, wire);

        var layer = assembled.Layers.Single(layer => layer.Kind == PromptLayerKind.Files);
        layer.Note.ShouldBe(DemoNote);
        layer.Text!.ShouldContain($"version `{PromptVersionRef.OfBuiltIn(PromptHash.Of(new BuiltInPrompts().Text(key), [Shipped]))}`");
        layer.Text!.ShouldContain("- `shipped.md` (0 KB)");
        assembled.Text.ShouldEndWith($"\n\n{layer.Text}");
    }
}
