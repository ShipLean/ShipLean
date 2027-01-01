using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Prompts;

// A waiting built-in update over MCP: prompts returns it, keep_prompt turns it down and save_prompt's took_in_built_in takes it in. Every test
// arranges a project of its own with Joel as its admin and Priya as a member, whose Brief version started from an earlier release's built-in.
[TestFixture]
public class PromptUpdateToolTests : McpFixture
{
    private const string Older = "The built-in of an earlier release.";
    private const string Mine = "Mine on the old base.";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly BuiltInPrompts BuiltIns = new();
    private static readonly string CurrentRef = PromptVersionRef.OfBuiltIn(BuiltIns.Hash(PromptKey.Brief)).ToString();
    private static readonly string OlderRef = PromptVersionRef.OfBuiltIn(PromptHash.Of(Older)).ToString();

    protected override bool WithProbeTools => false;

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ProjectAsync(bool behind = true, params PromptFile[] files)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
        var builder = new PromptVersionBuilder(project.Id, PromptKey.Brief).WithText(Mine).WithCreatedBy(SeedIds.Users.Joel).InUse();
        if (behind)
        {
            builder.WithBuiltInText(Older);
        }

        if (files.Length > 0)
        {
            builder.WithFiles(files).WithBuiltInFiles(new PromptFile("notes.md", "Old notes."));
        }

        await builder.InsertAsync(ConnectionString);
        return project;
    }

    private async Task<McpReply> CallAsync(string tool, Dictionary<string, object> arguments, TestUser? user = null)
        => await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWritePlan), tool, JsonSerializer.Serialize(arguments));

    private async Task<JsonElement> OkAsync(string tool, Dictionary<string, object> arguments)
    {
        var reply = await CallAsync(tool, arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        await TestContext.Out.WriteLineAsync(reply.Structured().GetRawText());
        return reply.Structured();
    }

    private Task<JsonElement> ReadAsync(ArrangedProject project)
        => OkAsync("prompts", new() { ["project"] = project.Key, ["prompt"] = "brief" });

    private static Dictionary<string, object> Keep(ArrangedProject project, string builtIn)
        => new() { ["project"] = project.Key, ["prompt"] = "brief", ["built_in"] = builtIn };

    private static Dictionary<string, object> Save(ArrangedProject project, string? tookIn = null, string? plan = null)
    {
        var arguments = new Dictionary<string, object>
        {
            ["project"] = project.Key, ["prompt"] = "brief", ["text"] = "Merged by hand.", ["note"] = "A change.", ["based_on"] = 1,
        };
        if (tookIn is not null)
        {
            arguments["took_in_built_in"] = tookIn;
        }

        if (plan is not null)
        {
            arguments["plan"] = plan;
        }

        return arguments;
    }

    private async Task<(int Versions, string? NewestBase, string? Kept)> RowsAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(int, string?, string?)>(
            """
            SELECT
                (SELECT count(*)::int FROM prompt_version WHERE project_id = @project),
                (SELECT base_hash FROM prompt_version WHERE project_id = @project ORDER BY number DESC LIMIT 1),
                (SELECT kept_built_in_hash FROM project_prompt WHERE project_id = @project)
            """,
            new { project = project.Id });
    }

    private static IReadOnlyList<string?> WarningKinds(JsonElement result)
        => [.. result.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("kind").GetString()).Where(kind => kind == "updateWaiting")];

    private static (string? Code, string? Field) Error(McpReply reply)
    {
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString(), error.GetProperty("field").GetString());
    }

    [Test]
    public async Task Prompts_WhenBehind_ShouldReturnTheUpdate()
    {
        var project = await ProjectAsync(files: new PromptFile("notes.md", "My notes."));

        var result = await ReadAsync(project);

        result.GetProperty("status").GetString().ShouldBe("builtInUpdated");
        var update = result.GetProperty("update");
        update.GetProperty("built_in").GetString().ShouldBe(CurrentRef);
        update.GetProperty("changed_on").GetString().ShouldNotBeNullOrEmpty();
        update.GetProperty("change").GetString().ShouldNotBeNull().ShouldContain($"-{Older}");
        update.GetProperty("merged_text").GetString().ShouldNotBeNull().ShouldContain("<<<<<<< yours\n" + Mine);
        update.GetProperty("applies_cleanly").GetBoolean().ShouldBeFalse();
        update.GetProperty("problem").ValueKind.ShouldBe(JsonValueKind.Null);
        var file = update.GetProperty("files").EnumerateArray().Single(f => f.GetProperty("name").GetString() == "notes.md");
        file.GetProperty("change").GetString().ShouldBe("removed");
        file.GetProperty("patch").GetString().ShouldNotBeNull().ShouldContain("-Old notes.");
        file.GetProperty("needs_you").GetString().ShouldBe("builtInRemoved");
        file.GetProperty("merged_text").GetString().ShouldBe("My notes.");
    }

    [Test]
    public async Task Prompts_WhenNotBehind_ShouldReturnNoUpdate()
    {
        var project = await ProjectAsync(behind: false);

        var result = await ReadAsync(project);

        result.GetProperty("status").GetString().ShouldBe("custom");
        result.TryGetProperty("update", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Prompts_WhenMember_ShouldReturnTheUpdate()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("prompts", new() { ["project"] = project.Key, ["prompt"] = "brief" }, TestUser.Priya);

        reply.Structured().GetProperty("can_edit").GetBoolean().ShouldBeFalse();
        reply.Structured().GetProperty("update").GetProperty("built_in").GetString().ShouldBe(CurrentRef);
    }

    // The text merges by itself and the 21 files can't be saved; the built-in arrived on a fixed day, long after the project's own base.
    [Test]
    public async Task Prompts_WhenTheMergedFilesCantBeSaved_ShouldSayWhyAndNotApplyCleanly()
    {
        var project = await ProjectAsync(behind: false);
        var older = "The built-in before a fixed day.";
        await new PromptVersionBuilder(project.Id, PromptKey.Brief).WithText(older).WithBuiltInText(older)
            .WithCreatedAt(new DateTimeOffset(2025, 3, 3, 12, 0, 0, TimeSpan.Zero))
            .WithFiles([.. Enumerable.Range(1, 21).Select(n => new PromptFile($"file{n}.md", "Text."))])
            .InUse().InsertAsync(ConnectionString);
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            "UPDATE prompt_built_in SET first_seen_at = @arrived WHERE prompt = 'brief' AND hash = @hash",
            new { arrived = new DateTime(2025, 5, 5, 12, 0, 0, DateTimeKind.Utc), hash = BuiltIns.Hash(PromptKey.Brief) });

        var update = (await ReadAsync(project)).GetProperty("update");

        update.GetProperty("changed_on").GetString().ShouldNotBeNull().ShouldStartWith("5 May");
        update.GetProperty("merged_text").GetString().ShouldNotBeNull().ShouldNotContain("<<<<<<<");
        update.GetProperty("applies_cleanly").GetBoolean().ShouldBeFalse();
        update.GetProperty("problem").GetString().ShouldNotBeNull().ShouldContain("20");
    }

    [Test]
    public async Task KeepPrompt_WhenNothingIsWaiting_ShouldConflict()
    {
        var project = await ProjectAsync(behind: false);

        var reply = await CallAsync("keep_prompt", Keep(project, CurrentRef));

        Error(reply).Code.ShouldBe("conflict");
        reply.Structured().GetProperty("error").GetProperty("message").GetString().ShouldBe("There is no built-in change to keep.");
        (await RowsAsync(project)).Kept.ShouldBeNull();
    }

    [Test]
    public async Task KeepPrompt_WhenAdmin_ShouldClearTheUpdate()
    {
        var project = await ProjectAsync();
        var builtIn = (await ReadAsync(project)).GetProperty("update").GetProperty("built_in").GetString()!;
        Usage.Clear();

        var reply = await CallAsync("keep_prompt", Keep(project, builtIn));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        await TestContext.Out.WriteLineAsync(reply.ResultText() + "\n" + reply.Structured().GetRawText());
        reply.ResultText().ShouldStartWith("Kept brief v1.");
        reply.Structured().GetProperty("status").GetString().ShouldBe("custom");
        reply.Structured().GetProperty("in_use_version").GetInt32().ShouldBe(1);
        (await ReadAsync(project)).TryGetProperty("update", out _).ShouldBeFalse();
        (await RowsAsync(project)).Kept.ShouldBe(BuiltIns.Hash(PromptKey.Brief));
        var called = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptMcpKeepCalled, Wait);
        called.Surface.ShouldBe(UsageSurface.Mcp);
        var kept = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptUpdateKept, Wait);
        kept.Surface.ShouldBe(UsageSurface.Mcp);
        kept.Source.ShouldBe("tool:keep_prompt");
        kept.Properties[UsageProps.Prompt].ShouldBe("brief");
        Usage.Events.Count(e => e.Name == UsageEventNames.PromptUpdateKept).ShouldBe(1);
    }

    [Test]
    public async Task KeepPrompt_WhenNewerBuiltInShipped_ShouldConflict()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("keep_prompt", Keep(project, OlderRef));

        Error(reply).ShouldBe(("conflict", "built_in"));
        (await RowsAsync(project)).Kept.ShouldBeNull();
    }

    [TestCase("1a2b3c4d")]
    [TestCase("built-in")]
    public async Task KeepPrompt_WhenBuiltInMalformed_ShouldBeValidationOnBuiltIn(string builtIn)
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("keep_prompt", Keep(project, builtIn));

        Error(reply).ShouldBe(("validation", "built_in"));
    }

    [Test]
    public async Task KeepPrompt_WhenMember_ShouldBeRefused()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("keep_prompt", Keep(project, CurrentRef), TestUser.Priya);

        Error(reply).Code.ShouldBe("forbidden");
        (await RowsAsync(project)).Kept.ShouldBeNull();
    }

    [Test]
    public async Task SavePrompt_WhenTookIn_ShouldClearTheUpdate()
    {
        var project = await ProjectAsync();
        var preview = await OkAsync("save_prompt", Save(project, CurrentRef));
        Usage.Clear();

        var applied = await OkAsync("save_prompt", Save(project, CurrentRef, preview.GetProperty("plan").GetString()));

        WarningKinds(preview).ShouldBeEmpty();
        WarningKinds(applied).ShouldBeEmpty();
        applied.GetProperty("status").GetString().ShouldBe("custom");
        (await RowsAsync(project)).NewestBase.ShouldBe(BuiltIns.Hash(PromptKey.Brief));
        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptSaved, Wait);
        saved.Properties[UsageProps.TookIn].ShouldBe(true);
        Usage.Events.Count(e => e.Name == UsageEventNames.PromptSaved).ShouldBe(1);
    }

    [Test]
    public async Task SavePrompt_WhenWithoutTookIn_ShouldWarnAndStayWaiting()
    {
        var project = await ProjectAsync();
        var preview = await OkAsync("save_prompt", Save(project));
        Usage.Clear();

        var applied = await OkAsync("save_prompt", Save(project, plan: preview.GetProperty("plan").GetString()));

        WarningKinds(preview).ShouldBe(["updateWaiting"]);
        preview.GetProperty("warnings").EnumerateArray().Last().GetProperty("message").GetString().ShouldNotBeNull()
            .ShouldContain("is waiting. It stays flagged after this save.");
        WarningKinds(applied).ShouldBe(["updateWaiting"]);
        applied.GetProperty("status").GetString().ShouldBe("builtInUpdated");
        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptSaved, Wait);
        saved.Properties[UsageProps.TookIn].ShouldBe(false);
    }

    [Test]
    public async Task SavePrompt_WhenNotWaiting_ShouldNotWarnOrCountTookIn()
    {
        var project = await ProjectAsync(behind: false);
        var preview = await OkAsync("save_prompt", Save(project));
        Usage.Clear();

        await OkAsync("save_prompt", Save(project, plan: preview.GetProperty("plan").GetString()));

        WarningKinds(preview).ShouldBeEmpty();
        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.PromptSaved, Wait);
        saved.Properties.ContainsKey(UsageProps.TookIn).ShouldBeFalse();
    }

    [Test]
    public async Task SavePrompt_WhenTheBehindVersionIsPaused_ShouldNotWarn()
    {
        var project = await ProjectAsync(behind: false);
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE project_prompt SET in_use_version_id = NULL WHERE project_id = @project", new { project = project.Id });
        }

        await new PromptVersionBuilder(project.Id, PromptKey.Brief).WithText(Mine).WithBuiltInText(Older).InsertAsync(ConnectionString);
        var arguments = Save(project);
        arguments["based_on"] = "built-in";
        var preview = await OkAsync("save_prompt", arguments);
        arguments["plan"] = preview.GetProperty("plan").GetString()!;

        var applied = await OkAsync("save_prompt", arguments);

        WarningKinds(preview).ShouldBeEmpty();
        WarningKinds(applied).ShouldBeEmpty();
    }

    [Test]
    public async Task SavePrompt_WhenTheUpdateWasKept_ShouldNotWarn()
    {
        var project = await ProjectAsync();
        (await CallAsync("keep_prompt", Keep(project, CurrentRef))).IsToolError().ShouldBeFalse();
        var preview = await OkAsync("save_prompt", Save(project));

        var applied = await OkAsync("save_prompt", Save(project, plan: preview.GetProperty("plan").GetString()));

        WarningKinds(preview).ShouldBeEmpty();
        WarningKinds(applied).ShouldBeEmpty();
    }

    [Test]
    public async Task Tools_WhenListed_ShouldSayHowToTakeInAnUpdatesFiles()
    {
        var listed = await PostAsync(await TokenAsync(TestUser.Joel, ReadOnly), """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");

        var tools = listed.Json().GetProperty("result").GetProperty("tools").EnumerateArray().ToList();
        var save = tools.Single(t => t.GetProperty("name").GetString() == "save_prompt");
        var descriptions = new[]
        {
            tools.Single(t => t.GetProperty("name").GetString() == "prompts").GetProperty("description").GetString()!,
            save.GetProperty("description").GetString()!,
            save.GetProperty("inputSchema").GetProperty("properties").GetProperty("took_in_built_in").GetProperty("description").GetString()!,
        };
        descriptions.ShouldAllBe(d => d.Contains("`merged_text` in `files`") && d.Contains("`remove_files`") && d.Contains("conflict marker") && d.Contains("`needs_you`"));
    }

    [TestCase(null, "current")]
    [TestCase("current", null)]
    [TestCase("current", "older")]
    public async Task SavePrompt_WhenTookInChangedAfterPreview_ShouldRefuse(string? previewed, string? applied)
    {
        var project = await ProjectAsync();
        string? Ref(string? which) => which switch { "current" => CurrentRef, "older" => OlderRef, _ => null };
        var plan = (await OkAsync("save_prompt", Save(project, Ref(previewed)))).GetProperty("plan").GetString();

        var reply = await CallAsync("save_prompt", Save(project, Ref(applied), plan));

        Error(reply).ShouldBe(("validation", "plan"));
        (await RowsAsync(project)).Versions.ShouldBe(1);
    }

    [Test]
    public async Task SavePrompt_WhenTookInIsNotCurrent_ShouldConflictOnTheArgument()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("save_prompt", Save(project, OlderRef));

        Error(reply).ShouldBe(("conflict", "took_in_built_in"));
    }

    [Test]
    public async Task SavePrompt_WhenTookInMalformed_ShouldBeValidationOnTheArgument()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("save_prompt", Save(project, "built-in"));

        Error(reply).ShouldBe(("validation", "took_in_built_in"));
    }
}
