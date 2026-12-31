using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Prompts;

// save_prompt over /mcp on a prompt with files. Every test first saves, on the web, a version with its own text and two files.
[TestFixture]
public class SavePromptFilesToolTests : McpFixture
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly PromptFile Notes = new("notes.md", "Read me first.\n");
    private static readonly PromptFile Stage = new("stage.py", "print(1)\n");

    private readonly DeployableBuiltIns _builtIns = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddSingleton<IBuiltInPrompts>(_ => _builtIns);
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [TearDown]
    public void Reset()
    {
        Host.ActAs(null);
        _builtIns.Current = new BuiltInPrompts();
    }

    private static string ErrorCode(McpReply reply) => reply.Structured().GetProperty("error").GetProperty("code").GetString()!;

    private static string? ErrorField(McpReply reply) => reply.Structured().GetProperty("error").GetProperty("field").GetString();

    private static string ErrorMessage(McpReply reply) => reply.Structured().GetProperty("error").GetProperty("message").GetString()!;

    private static Dictionary<string, object> Args(int basedOn, string prompt = "guide")
        => new() { ["project"] = "SHIP", ["prompt"] = prompt, ["note"] = "A change.", ["based_on"] = basedOn };

    private static object File(string name, string text) => new { name, text };

    private async Task<McpReply> CallAsync(Dictionary<string, object> args, TestUser? user = null)
        => await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWritePlan), "save_prompt", JsonSerializer.Serialize(args));

    private async Task<JsonElement> OkAsync(Dictionary<string, object> args)
    {
        var reply = await CallAsync(args);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    // Previews, then returns the arguments with the plan.
    private async Task<Dictionary<string, object>> PlannedAsync(Dictionary<string, object> args)
    {
        var preview = await OkAsync(args);
        return new(args) { ["plan"] = preview.GetProperty("plan").GetString()! };
    }

    // An admin saving on the web, through the same IPromptWrites.
    private async Task<int> AdminSavesAsync(IReadOnlyList<PromptFile> files, PromptKey key = PromptKey.Guide)
    {
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<IPromptWrites>().SaveAsync(
            SeedIds.Projects.Ship, key, new PromptSaveDto($"Seeded {Guid.NewGuid():N}\n", "On the web.", PromptVersionSource.Editor, files));
        return saved.InUseVersion!.Value;
    }

    private async Task<(int Number, string Text, IReadOnlyList<PromptFile> Files)> NewestAsync(string prompt = "guide")
    {
        await using var database = await OpenDatabaseAsync();
        var (number, text, files) = await database.QuerySingleAsync<(int, string, string)>(
            "SELECT number, text, files::text FROM prompt_version WHERE project_id = @project AND prompt = @prompt ORDER BY number DESC LIMIT 1",
            new { project = SeedIds.Projects.Ship, prompt });
        return (number, text, PromptFileRules.FromJson(files));
    }

    [Test]
    public async Task SavePrompt_WhenFilesAreNotMentioned_ShouldKeepThem()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["text"] = $"New text {Guid.NewGuid():N}\n";

        var applied = await OkAsync(await PlannedAsync(args));

        var newest = await NewestAsync();
        newest.Number.ShouldBe(basedOn + 1);
        newest.Text.ShouldBe((string)args["text"]);
        newest.Files.ShouldBe([Notes, Stage]);
        applied.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("name").GetString()).ShouldBe(["notes.md", "stage.py"]);
    }

    [Test]
    public async Task SavePrompt_WhenTheBuiltInHasFilesAndOnlyTextIsGiven_ShouldKeepThem()
    {
        _builtIns.Current = new ChangedBuiltInPrompts(
            new BuiltInPrompts(), new Dictionary<PromptKey, string>(),
            new Dictionary<PromptKey, IReadOnlyList<PromptFile>> { [PromptKey.Work] = [Notes, Stage] });
        var args = new Dictionary<string, object>
        {
            ["project"] = "SHIP", ["prompt"] = "work", ["note"] = "A change.", ["based_on"] = "built-in", ["text"] = "Only the text.\n",
        };

        await OkAsync(await PlannedAsync(args));

        (await NewestAsync("work")).Files.ShouldBe([Notes, Stage]);
    }

    [Test]
    public async Task SavePrompt_WhenAFileIsAddedAndAnotherRemoved_ShouldSaveBoth()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["files"] = new[] { File("scenes.md", "Scene one.\r\n") };
        args["remove_files"] = new[] { "NOTES.MD" };

        var preview = await OkAsync(args);
        args["plan"] = preview.GetProperty("plan").GetString()!;
        await OkAsync(args);

        (await NewestAsync()).Files.ShouldBe([Stage, new PromptFile("scenes.md", "Scene one.\n")]);
        preview.GetProperty("file_changes").EnumerateArray()
            .Select(c => (c.GetProperty("name").GetString(), c.GetProperty("change").GetString()))
            .ShouldBe([("scenes.md", "added"), ("notes.md", "removed")]);
        preview.GetProperty("file_changes")[0].GetProperty("patch").GetString().ShouldNotBeNull().ShouldContain("+Scene one.");
        preview.GetProperty("files").EnumerateArray().Select(f => (f.GetProperty("name").GetString(), f.GetProperty("bytes").GetInt32()))
            .ShouldBe([("stage.py", 9), ("scenes.md", 11)]);
    }

    [Test]
    public async Task SavePrompt_WhenOnlyAFileIsGiven_ShouldKeepTheText()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var before = await NewestAsync();
        var args = Args(basedOn);
        args["files"] = new[] { File("Stage.py", "print(2)\n") };

        await OkAsync(await PlannedAsync(args));

        var newest = await NewestAsync();
        newest.Text.ShouldBe(before.Text);
        newest.Files.ShouldBe([Notes, new PromptFile("Stage.py", "print(2)\n")]);
    }

    [TestCase("files")]
    [TestCase("remove_files")]
    public async Task SavePrompt_WhenTheFilesChangedSinceThePreview_ShouldRefuse(string argument)
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["files"] = new[] { File("scenes.md", "Previewed.\n") };
        var planned = await PlannedAsync(args);
        planned[argument] = argument == "files" ? new object[] { File("scenes.md", "Not previewed.\n") } : new[] { "stage.py" };

        var reply = await CallAsync(planned);

        ErrorCode(reply).ShouldBe("validation");
        ErrorField(reply).ShouldBe("plan");
        (await NewestAsync()).Number.ShouldBe(basedOn);
    }

    [Test]
    public async Task SavePrompt_WhenSomeoneSavedInBetween_ShouldRefuse()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("scenes.md", "Mine.\n") };
        var planned = await PlannedAsync(args);
        var theirs = await AdminSavesAsync([Notes, Stage]);

        var reply = await CallAsync(planned);

        ErrorCode(reply).ShouldBe("conflict");
        ErrorMessage(reply).ShouldContain($"it is now v{theirs}.");
        (await NewestAsync()).Files.ShouldBe([Notes, Stage]);
    }

    [Test]
    public async Task SavePrompt_WhenTheBuiltInChangedSinceThePreview_ShouldRefuse()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("scenes.md", "Mine.\n") };
        var planned = await PlannedAsync(args);
        _builtIns.Current = new ChangedBuiltInPrompts(new BuiltInPrompts(), new Dictionary<PromptKey, string> { [PromptKey.Guide] = "A newer guide." });

        var reply = await CallAsync(planned);

        ErrorCode(reply).ShouldBe("conflict");
        ErrorMessage(reply).ShouldContain("The built-in changed since the preview.");
        (await NewestAsync()).Number.ShouldBe(basedOn);
    }

    [Test]
    public async Task SavePrompt_WhenFilesAreKept_ShouldSayItHasFiles()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["text"] = $"Kept {Guid.NewGuid():N}\n";
        var planned = await PlannedAsync(args);
        Usage.Clear();

        await OkAsync(planned);

        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptSaved && e.Source == "tool:save_prompt", Wait);
        saved.Properties[UsageProps.HasFiles].ShouldBe(true);
    }

    [Test]
    public async Task SavePrompt_WhenAppliedTwice_ShouldRefuseTheSecond()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("scenes.md", "Once.\n") };
        var planned = await PlannedAsync(args);
        await OkAsync(planned);

        var reply = await CallAsync(planned);

        ErrorCode(reply).ShouldBe("conflict");
        (await NewestAsync()).Number.ShouldBe(basedOn + 1);
    }

    [Test]
    public async Task SavePrompt_WhenTheCallerIsNotAnAdmin_ShouldBeForbidden()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["remove_files"] = new[] { "notes.md" };

        var reply = await CallAsync(args, TestUser.Priya);

        ErrorCode(reply).ShouldBe("forbidden");
        (await NewestAsync()).Number.ShouldBe(basedOn);
    }

    [TestCase("""{"files":[{"name":"Notes.md","text":"x"}],"remove_files":["notes.md"]}""", "remove_files", "notes.md is in both files and remove_files.")]
    [TestCase("""{"remove_files":["gone.md"]}""", "remove_files", "There is no file called gone.md to remove.")]
    [TestCase("""{"files":[{"name":"notes.md","text":"Read me first.\n"}]}""", "text", "Nothing changed from the version in use.")]
    [TestCase("""{"remove_files":[null]}""", "remove_files", "remove_files has an empty name. Give the name of each file to remove.")]
    [TestCase("""{"remove_files":[" "]}""", "remove_files", "remove_files has an empty name. Give the name of each file to remove.")]
    [TestCase("{}", "text", "Nothing changed from the version in use.")]
    [TestCase("""{"files":[{"name":"a.md","text":"x"},{"name":"A.md","text":"y"}]}""", "files[1]", "There is already a file called A.md.")]
    [TestCase("""{"files":[{"name":"a.md"}]}""", "files[0]", "a.md can't be empty.")]
    public async Task SavePrompt_WhenTheFilesCannotBeSaved_ShouldRefuseNamingTheFile(string extra, string field, string message)
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        foreach (var property in JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(extra)!)
        {
            args[property.Key] = property.Value;
        }

        var reply = await CallAsync(args);

        ErrorCode(reply).ShouldBe("validation");
        ErrorField(reply).ShouldBe(field);
        ErrorMessage(reply).ShouldBe(message);
    }

    [Test]
    public async Task SavePrompt_WhenAFileHasABlank_ShouldWarnNamingTheFile()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("logo.md", "Put {{logo_block}} here.\n") };

        var preview = await OkAsync(args);

        var warning = preview.GetProperty("warnings").EnumerateArray().Single(w => w.GetProperty("kind").GetString() == "placeholderInFile");
        warning.GetProperty("file").GetString().ShouldBe("logo.md");
        warning.GetProperty("placeholder").GetString().ShouldBe("{{logo_block}}");
    }

    [Test]
    public async Task SavePrompt_WhenAFileHasBackticks_ShouldFenceThePreviewWithMore()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("fences.md", "`````\ninside\n`````\n") };

        var reply = await CallAsync(args);

        var shown = string.Join("\n", reply.Texts());
        Regex.Match(shown, "(`+)diff\n").Groups[1].Value.Length.ShouldBe(6);
        shown.ShouldContain("+`````\n``````");
    }

    [Test]
    public async Task SavePrompt_WhenOnlyTheCapitalsOfANameChange_ShouldSaveTheNewName()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["files"] = new[] { File("Notes.md", Notes.Text) };

        var preview = await OkAsync(args);
        args["plan"] = preview.GetProperty("plan").GetString()!;
        await OkAsync(args);

        var change = preview.GetProperty("file_changes").EnumerateArray().Single();
        (change.GetProperty("change").GetString(), change.GetProperty("patch").GetString()).ShouldBe(("changed", string.Empty));
        (await NewestAsync()).Files.ShouldBe([Notes with { Name = "Notes.md" }, Stage]);
    }

    [Test]
    public async Task SavePrompt_WhenFilesIsEmpty_ShouldKeepThem()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["text"] = $"Empty list {Guid.NewGuid():N}\n";
        args["files"] = Array.Empty<object>();

        await OkAsync(await PlannedAsync(args));

        (await NewestAsync()).Files.ShouldBe([Notes, Stage]);
    }

    [Test]
    public async Task SavePrompt_WhenTheMergedFilesAreOverTwenty_ShouldRefuse()
    {
        var basedOn = await AdminSavesAsync([Notes, Stage]);
        var args = Args(basedOn);
        args["files"] = Enumerable.Range(1, 19).Select(n => File($"more-{n}.md", "More.\n")).ToArray();

        var reply = await CallAsync(args);

        ErrorField(reply).ShouldBe("files");
        ErrorMessage(reply).ShouldBe("A prompt has at most 20 files.");
    }

    [Test]
    public async Task SavePrompt_WhenAFileIsOver64Kb_ShouldRefuse()
    {
        var basedOn = await AdminSavesAsync([Notes]);
        var args = Args(basedOn);
        args["files"] = new[] { File("big.md", new string('a', 65_537)) };

        var reply = await CallAsync(args);

        ErrorField(reply).ShouldBe("files[0]");
        ErrorMessage(reply).ShouldBe("big.md is at most 64 KB.");
    }

    // The built-ins of the running release, swapped by a test to stand in for a deploy.
    private sealed class DeployableBuiltIns : IBuiltInPrompts
    {
        public IBuiltInPrompts Current { get; set; } = new BuiltInPrompts();

        public IReadOnlyList<PromptStageFacts> Stages => Current.Stages;

        public IReadOnlyList<PromptFacts> All => Current.All;

        public string ServerInstructions => Current.ServerInstructions;

        public IReadOnlyList<PromptBuiltInOnlyDto> BuiltInOnly => Current.BuiltInOnly;

        public PromptFacts Facts(PromptKey key) => Current.Facts(key);

        public string Text(PromptKey key) => Current.Text(key);

        public IReadOnlyList<PromptFile> Files(PromptKey key) => Current.Files(key);

        public string Hash(PromptKey key) => Current.Hash(key);
    }
}
