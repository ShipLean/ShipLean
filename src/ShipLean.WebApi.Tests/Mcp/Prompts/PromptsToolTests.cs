using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Prompts;

// The prompts tool over the real reads. Each test makes its versions on a prompt no other test in the class touches. Joel administers SHIP; Priya is a member there; PART is not Joel's.
[TestFixture]
public class PromptsToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private async Task<JsonElement> ReadAsync(string arguments, TestUser? user = null)
    {
        var reply = await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadOnly), "prompts", arguments);
        return reply.Structured();
    }

    private static string ErrorCode(JsonElement structured) => structured.GetProperty("error").GetProperty("code").GetString()!;

    private static string? ErrorField(JsonElement structured) => structured.GetProperty("error").GetProperty("field").GetString();

    private Task<Guid> VersionAsync(PromptKey key, string text, bool inUse = false, int? number = null)
    {
        var builder = new PromptVersionBuilder(SeedIds.Projects.Ship, key).WithText(text);
        if (number is { } n)
        {
            builder.WithNumber(n);
        }

        return (inUse ? builder.InUse() : builder).InsertAsync(ConnectionString);
    }

    [Test]
    public async Task Prompts_WhenNoPrompt_ShouldListEveryPromptWithStatusAndInUseVersion()
    {
        await VersionAsync(PromptKey.Guide, "One.");
        await VersionAsync(PromptKey.Guide, "Two.", inUse: true);

        var result = await ReadAsync("""{"project":"SHIP"}""");

        var lines = result.GetProperty("prompts").EnumerateArray().ToList();
        lines.Count.ShouldBe(Enum.GetValues<PromptKey>().Length);
        var guide = lines.Single(l => l.GetProperty("key").GetString() == "guide");
        guide.GetProperty("status").GetString().ShouldBe("custom");
        guide.GetProperty("in_use_version").GetInt32().ShouldBe(2);
        guide.GetProperty("versions").GetInt32().ShouldBe(2);
        lines[0].GetProperty("stage").GetString().ShouldNotBeNullOrEmpty();
        result.GetProperty("custom_count").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        result.GetProperty("can_edit").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Prompts_WhenOlderVersionInUse_ShouldListThatVersionAsInUse()
    {
        await VersionAsync(PromptKey.Lead, "One.", inUse: true, number: 1);
        await VersionAsync(PromptKey.Lead, "Two.", number: 2);

        var result = await ReadAsync("""{"project":"SHIP"}""");

        var lead = result.GetProperty("prompts").EnumerateArray().Single(l => l.GetProperty("key").GetString() == "lead");
        lead.GetProperty("status").GetString().ShouldBe("custom");
        lead.GetProperty("in_use_version").GetInt32().ShouldBe(1);
        lead.GetProperty("versions").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task Prompts_WhenHistoryButBuiltInInUse_ShouldListNullInUseVersion()
    {
        await VersionAsync(PromptKey.Retro, "One.", number: 1);

        var result = await ReadAsync("""{"project":"SHIP"}""");

        var retro = result.GetProperty("prompts").EnumerateArray().Single(l => l.GetProperty("key").GetString() == "retro");
        retro.GetProperty("status").GetString().ShouldBe("usingBuiltIn");
        retro.GetProperty("in_use_version").ValueKind.ShouldBe(JsonValueKind.Null);
        retro.GetProperty("versions").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task Prompts_WhenPromptGiven_ShouldReturnTheInUseTextAndHistoryWithAgent()
    {
        await VersionAsync(PromptKey.Work, "Old work text.");
        var newest = await VersionAsync(PromptKey.Work, "Current work text.", inUse: true);
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE prompt_version SET agent_name = 'Claude Code (claude.ai)' WHERE id = @newest", new { newest });
        }

        var result = await ReadAsync("""{"project":"SHIP","prompt":"work"}""");

        result.GetProperty("key").GetString().ShouldBe("work");
        result.GetProperty("text_of").GetString().ShouldBe("v2");
        result.GetProperty("text").GetString().ShouldBe("Current work text.");
        result.GetProperty("in_use_version").GetInt32().ShouldBe(2);
        var versions = result.GetProperty("versions").EnumerateArray().ToList();
        versions.Select(v => v.GetProperty("number").GetInt32()).ShouldBe([2, 1]);
        versions[0].GetProperty("agent").GetString().ShouldBe("Claude Code (claude.ai)");
        versions[0].GetProperty("in_use").GetBoolean().ShouldBeTrue();
        versions[1].GetProperty("agent").ValueKind.ShouldBe(JsonValueKind.Null);
        versions[0].TryGetProperty("text", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Prompts_WhenVersionGiven_ShouldReturnThatVersionsText()
    {
        await VersionAsync(PromptKey.Brief, "First brief text.");
        await VersionAsync(PromptKey.Brief, "Second brief text.", inUse: true);

        var result = await ReadAsync("""{"project":"SHIP","prompt":"brief","version":1}""");

        result.GetProperty("text_of").GetString().ShouldBe("v1");
        result.GetProperty("text").GetString().ShouldBe("First brief text.");
    }

    [Test]
    public async Task Prompts_WhenBuiltInGiven_ShouldReturnTheBuiltInText()
    {
        await VersionAsync(PromptKey.Fix, "A custom fix text.", inUse: true);

        var result = await ReadAsync("""{"project":"SHIP","prompt":"fix","version":"built-in"}""");

        result.GetProperty("text_of").GetString().ShouldBe("built-in");
        var text = result.GetProperty("text").GetString();
        text.ShouldNotBeNullOrEmpty();
        text.ShouldNotBe("A custom fix text.");
    }

    [Test]
    public async Task Prompts_WhenPromptGiven_ShouldKeepTheBackticksInTheFacts()
    {
        var result = await ReadAsync("""{"project":"SHIP","prompt":"codeReviewer"}""", TestUser.Priya);

        result.GetProperty("served_by").GetString().ShouldBe("`planning_guide` part `code_reviewer`");
        result.GetProperty("when_runs").GetString()!.ShouldContain("`log_review`");
    }

    [Test]
    public async Task Prompts_WhenMember_ShouldRead()
    {
        var result = await ReadAsync("""{"project":"SHIP","prompt":"codeReviewer"}""", TestUser.Priya);

        result.GetProperty("can_edit").GetBoolean().ShouldBeFalse();
        result.GetProperty("text_of").GetString().ShouldBe("built-in");
    }

    [Test]
    public async Task Prompts_WhenVersionUnknown_ShouldBeNotFound()
    {
        var result = await ReadAsync("""{"project":"SHIP","prompt":"guide","version":99}""");

        ErrorCode(result).ShouldBe("not_found");
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("\"abc\"")]
    [TestCase("\"v\"")]
    [TestCase("\"v0\"")]
    [TestCase("\"v-1\"")]
    [TestCase("\"vv3\"")]
    [TestCase("\"v3.5\"")]
    public async Task Prompts_WhenVersionInvalid_ShouldBeValidationOnVersion(string version)
    {
        var result = await ReadAsync($$"""{"project":"SHIP","prompt":"guide","version":{{version}}}""");

        ErrorCode(result).ShouldBe("validation");
        ErrorField(result).ShouldBe("version");
        result.GetProperty("error").GetProperty("message").GetString().ShouldBe("version must be a version number such as 3, or built-in.");
    }

    [TestCase("v1")]
    [TestCase("V1")]
    public async Task Prompts_WhenVersionIsWrittenWithAV_ShouldReturnThatVersionsText(string version)
    {
        await VersionAsync(PromptKey.PlanReviewer, "Reviewer text.", inUse: true);

        var result = await ReadAsync($$"""{"project":"SHIP","prompt":"planReviewer","version":"{{version}}"}""");

        result.GetProperty("text_of").GetString().ShouldBe("v1");
        result.GetProperty("text").GetString().ShouldBe("Reviewer text.");
    }

    [Test]
    public async Task Prompts_WhenNotMember_ShouldBeNotFound()
    {
        var result = await ReadAsync("""{"project":"PART","prompt":"guide"}""");

        ErrorCode(result).ShouldBe("not_found");
    }

    [Test]
    public async Task Prompts_WhenAFileIsAskedFor_ShouldReturnItsRawText()
    {
        const string raw = "Line.\n<claude-code>\nOnly some.\n</claude-code>\n{{logo_block}}\n";
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Report).WithNumber(1).WithText("One.")
            .WithFiles(new PromptFile("notes.md", raw)).InUse().InsertAsync(ConnectionString);
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Report).WithNumber(2).WithText("Two.")
            .WithFiles(new PromptFile("notes.md", "Newer.")).InsertAsync(ConnectionString);

        var listed = await ReadAsync("""{"project":"SHIP","prompt":"report"}""");
        var inUse = await ReadAsync("""{"project":"SHIP","prompt":"report","file":"Notes.md"}""");
        var asked = await ReadAsync("""{"project":"SHIP","prompt":"report","version":2,"file":"notes.md"}""");
        var missing = await ReadAsync("""{"project":"SHIP","prompt":"report","file":"gone.md"}""");

        listed.GetProperty("text").GetString().ShouldBe("One.");
        var line = listed.GetProperty("files").EnumerateArray().Single();
        line.GetProperty("name").GetString().ShouldBe("notes.md");
        line.GetProperty("bytes").GetInt32().ShouldBe(System.Text.Encoding.UTF8.GetByteCount(raw));
        inUse.GetProperty("text").GetString().ShouldBe(raw);
        inUse.GetProperty("opened_file").GetString().ShouldBe("notes.md");
        asked.GetProperty("text").GetString().ShouldBe("Newer.");
        listed.GetProperty("text_of").GetString().ShouldBe("v1");
        inUse.GetProperty("text_of").GetString().ShouldBe("notes.md of v1");
        asked.GetProperty("text_of").GetString().ShouldBe("notes.md of v2");
        ErrorCode(missing).ShouldBe("not_found");
        missing.GetProperty("error").GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("Its files: notes.md.");
    }

    [Test]
    public async Task Prompts_WhenTheBuiltInHasFiles_ShouldListThemAllAndOpenOne()
    {
        var names = new BuiltInPrompts().Files(PromptKey.SprintDemo).Select(file => file.Name).ToList();

        var listed = await ReadAsync("""{"project":"SHIP","prompt":"sprintDemo"}""");
        var opened = await ReadAsync($$"""{"project":"SHIP","prompt":"sprintDemo","file":"{{names[^1]}}"}""");

        names.Count.ShouldBeGreaterThan(1);
        listed.GetProperty("files").EnumerateArray().Select(file => file.GetProperty("name").GetString()).ShouldBe(names);
        opened.GetProperty("text_of").GetString().ShouldBe($"{names[^1]} of built-in");
    }

    [Test]
    public async Task Prompts_WhenAHashedBuiltInIsAskedFor_ShouldPointToPromptFile()
    {
        var result = await ReadAsync("""{"project":"SHIP","prompt":"sprintDemo","version":"built-in@0a1b2c3d","file":"notes.md"}""");

        ErrorCode(result).ShouldBe("validation");
        ErrorField(result).ShouldBe("version");
        result.GetProperty("error").GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("prompt_file");
    }
}
