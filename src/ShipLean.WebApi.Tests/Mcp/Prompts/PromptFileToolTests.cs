using System.Text.Json;
using Dapper;
using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Prompts;

// C8: prompt_file over /mcp. Joel is in SHIP and not in PART. Each test owns the prompt keys and versions it asserts on.
[TestFixture]
public class PromptFileToolTests : McpFixture
{
    private const string Sections = "All.\n<claude-code>\nFor Claude.\n</claude-code>\n<cursor>\nFor Cursor.\n</cursor>\n";

    protected override bool WithProbeTools => false;

    private async Task<McpReply> OpenAsync(object arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "prompt_file", JsonSerializer.Serialize(arguments));

    private static string Text(McpReply reply) => reply.Structured().GetProperty("text").GetString()!;

    private static JsonElement Error(McpReply reply) => reply.Structured().GetProperty("error");

    private async Task<int> SaveVersionAsync(PromptKey key, int number, params PromptFile[] files)
    {
        await new PromptVersionBuilder(SeedIds.Projects.Ship, key).WithNumber(number).WithFiles(files).InUse().InsertAsync(ConnectionString);
        return number;
    }

    private async Task InsertBuiltInAsync(PromptKey key, string hash, string fileText)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO prompt_built_in (prompt, hash, text, files, first_seen_at) VALUES (@prompt, @hash, 'Old.', @files::jsonb, now())",
            new { prompt = PromptKeys.ToWire(key), hash, files = JsonSerializer.Serialize(new[] { new PromptFile("a.md", fileText) }, JsonSerializerOptions.Web) });
    }

    private async Task<string> ItemKeyAsync(Guid projectId)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(projectId).InsertAsync(connection);
        return await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }

    private async Task<IReadOnlyList<Row>> RowsAsync(PromptKey key)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<Row>(
            "SELECT file, version, item_key AS ItemKey, agent, user_id AS UserId FROM prompt_serving WHERE prompt = @prompt ORDER BY served_at",
            new { prompt = PromptKeys.ToWire(key) })];
    }

    [Test]
    public async Task PromptFile_WhenTheVersionHasIt_ShouldReturnTheExactText()
    {
        const string script = "print('é')\n\n  # indented  \n";
        await SaveVersionAsync(PromptKey.Work, 1, new PromptFile("stage.py", script));
        var item = await ItemKeyAsync(SeedIds.Projects.Ship);

        var reply = await OpenAsync(new { project = "SHIP", prompt = "work", name = "Stage.py", version = "v1", item });

        var result = reply.Structured();
        Text(reply).ShouldBe(script);
        reply.Texts()[1].ShouldBe(script);
        (result.GetProperty("project").GetString(), result.GetProperty("prompt").GetString(), result.GetProperty("name").GetString(),
            result.GetProperty("version").GetString(), result.GetProperty("bytes").GetInt32()).ShouldBe(("SHIP", "work", "stage.py", "v1", 28));
        result.GetProperty("open_url").GetString()!.ShouldEndWith("/p/SHIP/ways-of-working?prompt=work");
        (await RowsAsync(PromptKey.Work)).ShouldBe([new Row("stage.py", 1, item, PromptAgents.Other, SeedIds.Users.Joel)]);
    }

    [Test]
    public async Task PromptFile_WhenANewerVersionWasSaved_ShouldStillReturnTheAskedOne()
    {
        await SaveVersionAsync(PromptKey.Brief, 1, new PromptFile("a.md", "First."));
        await SaveVersionAsync(PromptKey.Brief, 2, new PromptFile("a.md", "Second."));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "brief", name = "a.md", version = 1 });

        Text(reply).ShouldBe("First.");
    }

    [Test]
    public async Task PromptFile_WhenANewerBuiltInShipped_ShouldStillReturnTheAskedOne()
    {
        await InsertBuiltInAsync(PromptKey.Lead, new string('a', 64), "Old built-in.");

        var reply = await OpenAsync(new { project = "SHIP", prompt = "lead", name = "a.md", version = "built-in@aaaaaaaa" });

        Text(reply).ShouldBe("Old built-in.");
    }

    [Test]
    public async Task PromptFile_WhenTheNameIsUnknown_ShouldListTheNames()
    {
        await SaveVersionAsync(PromptKey.Report, 1, new PromptFile("a.md", "A."), new PromptFile("b.py", "B."));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "report", name = "c.md", version = "v1" });

        Error(reply).GetProperty("code").GetString().ShouldBe("not_found");
        Error(reply).GetProperty("message").GetString()!.ShouldContain("Its files: a.md, b.py.");
        (await RowsAsync(PromptKey.Report)).ShouldBeEmpty();
    }

    [Test]
    public async Task PromptFile_WhenTheCallerIsNotAMember_ShouldBeNotFound()
    {
        await new PromptVersionBuilder(SeedIds.Projects.Part, PromptKey.Work).WithNumber(1).WithFiles(new PromptFile("a.md", "Theirs."))
            .InsertAsync(ConnectionString);

        var reply = await OpenAsync(new { project = "PART", prompt = "work", name = "a.md", version = "v1" });

        Error(reply).GetProperty("code").GetString().ShouldBe("not_found");
        reply.Body.ShouldNotContain("Theirs.");
    }

    [Test]
    public async Task PromptFile_WhenThereIsNoProject_ShouldReadTheBuiltIn()
    {
        var builtIns = new ShipLean.WebApi.Features.Prompts.BuiltInPrompts();
        var file = builtIns.Files(PromptKey.SprintDemo)[0];
        var version = PromptVersionRef.OfBuiltIn(builtIns.Hash(PromptKey.SprintDemo)).ToString();

        var reply = await OpenAsync(new { prompt = "sprintDemo", name = file.Name, version });

        Text(reply).ShouldBe(PromptFilesBlock.TextFor(file, PromptAgents.Other));
        reply.Structured().GetProperty("open_url").GetString()!.ShouldNotContain("/p/");
        (await RowsAsync(PromptKey.SprintDemo)).ShouldBeEmpty();
    }

    [Test]
    public async Task PromptFile_WhenAVersionComesWithoutAProject_ShouldBeRefused()
    {
        await SaveVersionAsync(PromptKey.Fix, 1, new PromptFile("a.md", "Ours."));

        var number = await OpenAsync(new { prompt = "fix", name = "a.md", version = "v1" });
        var bare = await OpenAsync(new { prompt = "fix", name = "a.md", version = "built-in" });

        Error(number).GetProperty("code").GetString().ShouldBe("validation");
        Error(number).GetProperty("field").GetString().ShouldBe("project");
        Error(bare).GetProperty("field").GetString().ShouldBe("version");
    }

    [Test]
    public async Task PromptFile_WhenTheItemIsInAnotherProject_ShouldNotLogIt()
    {
        await SaveVersionAsync(PromptKey.Retro, 1, new PromptFile("a.md", "A."));
        var item = await ItemKeyAsync(SeedIds.Projects.Part);

        var reply = await OpenAsync(new { project = "SHIP", prompt = "retro", name = "a.md", version = "v1", item });

        Text(reply).ShouldBe("A.");
        (await RowsAsync(PromptKey.Retro)).Select(row => row.ItemKey).ShouldBe([null]);
    }

    [Test]
    public async Task PromptFile_WhenTheHashFitsTwoBuiltIns_ShouldBeRefused()
    {
        await InsertBuiltInAsync(PromptKey.Guide, "bbbbbbbb" + new string('1', 56), "One.");
        await InsertBuiltInAsync(PromptKey.Guide, "bbbbbbbb" + new string('2', 56), "Two.");

        var reply = await OpenAsync(new { prompt = "guide", name = "a.md", version = "built-in@bbbbbbbb" });

        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
    }

    [Test]
    public async Task PromptFile_WhenTheListNamesAnAgent_ShouldFilterForThatOne()
    {
        await SaveVersionAsync(PromptKey.IssueProposal, 1, new PromptFile("a.md", Sections));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "issueProposal", name = "a.md", version = "v1", agent = PromptAgents.Cursor });

        Text(reply).ShouldContain("For Cursor.");
        Text(reply).ShouldNotContain("For Claude.");
        (await RowsAsync(PromptKey.IssueProposal)).Select(row => row.Agent).ShouldBe([PromptAgents.Cursor]);
    }

    [Test]
    public async Task PromptFile_WhenMarkdownHasAgentSections_ShouldFilterThem()
    {
        await SaveVersionAsync(PromptKey.PlanReviewer, 1, new PromptFile("a.md", Sections));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "planReviewer", name = "a.md", version = "v1" });

        Text(reply).ShouldContain("All.");
        Text(reply).ShouldNotContain("For Claude.");
        reply.Structured().GetProperty("bytes").GetInt32().ShouldBe(Sections.Length);
    }

    [Test]
    public async Task PromptFile_WhenPython_ShouldNot()
    {
        await SaveVersionAsync(PromptKey.CodeReviewer, 1, new PromptFile("a.py", Sections));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "codeReviewer", name = "a.py", version = "v1" });

        Text(reply).ShouldBe(Sections);
    }

    [Test]
    public async Task PromptFile_WhenTheVersionIsOnlyInAnotherProject_ShouldBeNotFound()
    {
        await new PromptVersionBuilder(SeedIds.Projects.Part, PromptKey.Retro).WithNumber(7).WithFiles(new PromptFile("a.md", "Theirs."))
            .InsertAsync(ConnectionString);

        var reply = await OpenAsync(new { project = "SHIP", prompt = "retro", name = "a.md", version = "v7" });

        Error(reply).GetProperty("code").GetString().ShouldBe("not_found");
        reply.Body.ShouldNotContain("Theirs.");
    }

    [Test]
    public async Task PromptFile_WhenTheItemIsNotAKey_ShouldOpenAndNotLogIt()
    {
        await SaveVersionAsync(PromptKey.Fix, 2, new PromptFile("odd-item.md", "A."));

        var reply = await OpenAsync(new { project = "SHIP", prompt = "fix", name = "odd-item.md", version = "v2", item = "SHIP-1\u0000" });

        Text(reply).ShouldBe("A.");
        (await RowsAsync(PromptKey.Fix)).Where(row => row.File == "odd-item.md").Select(row => row.ItemKey).ShouldBe([null]);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public async Task PromptFile_WhenThereIsNoName_ShouldBeRefused(string? name)
    {
        var reply = await OpenAsync(new { project = "SHIP", prompt = "fix", name, version = "v1" });

        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
        Error(reply).GetProperty("field").GetString().ShouldBe("name");
    }

    private sealed record Row(string? File, int? Version, string? ItemKey, string Agent, Guid? UserId);
}
