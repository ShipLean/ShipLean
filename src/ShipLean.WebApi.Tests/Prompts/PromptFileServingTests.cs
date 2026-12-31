using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.IssueIntake.Rounds;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.IssueIntake;
using ShipLean.TestSupport.Plans;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Prompts;

// C7: each place that serves a prompt tells the agent about its files, over the real resolver.
[TestFixture]
public class PromptFileServingTests : McpFixture
{
    private const string Tool = "with the `prompt_file` tool of the ShipLean MCP server: ";
    private readonly BuiltInsWithFiles _builtIns = new();
    private PlanSeedKeys _keys = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<IBuiltInPrompts>();
        services.AddSingleton<IBuiltInPrompts>(_builtIns);
        services.AddSingleton<FixedIssueIntakeSettings>();
        services.AddScoped<IIssueIntakeSettings>(sp => sp.GetRequiredService<FixedIssueIntakeSettings>());
    };

    [OneTimeSetUp]
    public async Task SeedPlanAsync()
    {
        Host.ActAs(SeedIds.Users.Joel);
        _keys = await PlanTreeSeed.SeedAsync(Host.Services, SeedIds.Projects.Ship, PlanFixture.FeatureEditor);
    }

    [SetUp]
    public void ResetBuiltInFiles() => _builtIns.FixFiles = [];

    [TearDown]
    public async Task CompleteLeftoverJobsAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE issue_job SET status = 'done', done_at = now() WHERE status = 'pending'");
    }

    private Task UseAsync(Guid project, PromptKey key, string text, int number, params PromptFile[] files)
        => new PromptVersionBuilder(project, key).WithText(text).WithNumber(number).WithFiles(files).InUse().InsertAsync(ConnectionString);

    private async Task<string> MarkdownAsync(TestUser user, string tool, string arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(user, ReadOnly), tool, arguments);
        reply.IsToolError().ShouldBeFalse();
        return reply.Structured().GetProperty("markdown").GetString()!;
    }

    [Test]
    public async Task Guide_WhenTheProjectsVersionHasFiles_ShouldListThemWithTheVersion()
    {
        await UseAsync(SeedIds.Projects.Ship, PromptKey.Fix, "A fix part with files.", 4, new PromptFile("how.md", "How."), new PromptFile("stage.py", "stage()"));

        var guide = await MarkdownAsync(TestUser.Joel, "planning_guide", """{"part":"fix","project":"SHIP"}""");

        guide.ShouldContain(
            "A fix part with files.\n\n## Files\n\nOpen a file at the step that needs it, " + Tool
            + "project `SHIP`, prompt `fix`, version `v4` and the file's name.\n\n- `how.md` (0 KB)\n- `stage.py` (0 KB)\n");
    }

    [Test]
    public async Task Guide_WhenThereIsNoProject_ShouldListTheBuiltIns()
    {
        _builtIns.FixFiles = [new PromptFile("how.md", "How.")];

        var guide = await MarkdownAsync(TestUser.Kai, "planning_guide", """{"part":"fix"}""");

        var version = PromptVersionRef.OfBuiltIn(_builtIns.Hash(PromptKey.Fix));
        guide.ShouldContain(
            $"{_builtIns.Text(PromptKey.Fix).TrimEnd('\n')}\n\n## Files\n\nOpen a file at the step that needs it, {Tool}prompt `fix`, version `{version}` and the file's name.\n\n- `how.md` (0 KB)\n");
    }

    [Test]
    public async Task TaskBrief_WhenTheReportHasFiles_ShouldListThemAfterTheReport()
    {
        await UseAsync(SeedIds.Projects.Ship, PromptKey.Brief, "Brief for {{task_key}}.\n\n{{report_template}}\n\nBrief ends.", 2, new PromptFile("brief.md", "B."));
        await UseAsync(SeedIds.Projects.Ship, PromptKey.Report, "Report text.", 3, new PromptFile("report.md", "R."));
        var task = _keys.Tasks.Values.First();

        var brief = await MarkdownAsync(TestUser.Joel, "get_brief", $$"""{"item":"{{task}}"}""");

        brief.ShouldContain(
            $"Report text.\n\n## Files\n\nOpen a file at the step that needs it, {Tool}project `SHIP`, prompt `report`, version `v3`, item `{task}` and the file's name.\n\n- `report.md` (0 KB)\n");
        brief.ShouldContain(
            $"Brief ends.\n\n## Files\n\nOpen a file at the step that needs it, {Tool}project `SHIP`, prompt `brief`, version `v2`, item `{task}` and the file's name.\n\n- `brief.md` (0 KB)\n");
        brief.IndexOf("`report.md`", StringComparison.Ordinal).ShouldBeLessThan(brief.IndexOf("Brief ends.", StringComparison.Ordinal));
    }

    [Test]
    public async Task StoryBrief_WhenTheLeadHasFiles_ShouldListThemAfterTheFilledLead()
    {
        await UseAsync(SeedIds.Projects.Ship, PromptKey.Lead, "Lead for {{story_key}}.", 5, new PromptFile("lead.md", "L."));
        var story = _keys.Stories.Values.First();

        var brief = await MarkdownAsync(TestUser.Joel, "get_brief", $$"""{"item":"{{story}}"}""");

        brief.ShouldContain(
            $"Lead for {story}.\n\n## Files\n\nOpen a file at the step that needs it, {Tool}project `SHIP`, prompt `lead`, version `v5`, item `{story}` and the file's name.\n\n- `lead.md` (0 KB)\n");
    }

    [Test]
    public async Task IssueRound_WhenThePromptHasFiles_ShouldHoldTheirText()
    {
        // This fixture's Api is signed out, for MCP; the arrange calls the REST API as Joel.
        using var client = Host.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthentication.UserHeader, SeedIds.Users.Joel.ToString());
        var api = new ApiClient(client);
        AgentDispatchArrange arranged;
        await using (var database = await OpenDatabaseAsync())
        {
            arranged = await AgentDispatchArrange.CreateAsync(database, api, true);
        }

        await UseAsync(arranged.Project.Id, PromptKey.IssueProposal, "Propose it. Read `how.md`.", 1, new PromptFile("how.md", "Cite the changelog."));
        var item = await arranged.CreateItemAsync(api);
        var repository = $"shiplean-tests/prompt-files-{Guid.NewGuid():N}";
        var issue = await Host.Services.GetRequiredService<IGitHubIssueStore>().InsertAsync(
            new IssueRef(IssueRef.GitHubHost, repository, 1), arranged.Project.Id, item.Id, "reporter", "Login button says Sing in", "The issue body.", IssuePhase.Proposing);
        await using var database2 = await OpenDatabaseAsync();
        var projectKey = await database2.QuerySingleAsync<string>("SELECT key FROM project WHERE id = @id", new { id = arranged.Project.Id });
        Host.Services.GetRequiredService<FixedIssueIntakeSettings>()
            .Take(new IssueIntakeProject(arranged.Project.Id, projectKey, repository, SeedIds.Users.Joel, 5));
        await using (var transaction = await database2.BeginTransactionAsync())
        {
            (await Host.Services.GetRequiredService<IIssueProposalSessions>().RequestRoundAsync(issue.Id, false, transaction)).ShouldBe(RoundRequest.Requested);
            await transaction.CommitAsync();
        }

        (await Host.Services.GetRequiredService<RoundJobWorker>().RunNextAsync(CancellationToken.None)).ShouldBeTrue();

        var body = (await AgentDispatchArrange.DeliveriesAsync(database2, item.Id)).ShouldHaveSingleItem().Body;
        var prompt = JsonNode.Parse(body)!["guidance"]![0]!["body"]!.GetValue<string>();
        prompt.ShouldStartWith(
            "Propose it. Read `how.md`.\n\n## Files\n\nThe files this prompt names. Where a step says to read one, read it here.\n\n### how.md\n\n```\nCite the changelog.\n```");
        prompt.ShouldContain(RoundPrompt.SafetyLines);
        prompt.ShouldNotContain("prompt_file");
    }

    // The real built-ins, with files of the test's choosing under the fix part: no planning guide part comes with files.
    private sealed class BuiltInsWithFiles : IBuiltInPrompts
    {
        private readonly BuiltInPrompts _inner = new();

        public IReadOnlyList<PromptFile> FixFiles { get; set; } = [];

        public IReadOnlyList<PromptStageFacts> Stages => _inner.Stages;

        public IReadOnlyList<PromptFacts> All => _inner.All;

        public string ServerInstructions => _inner.ServerInstructions;

        public IReadOnlyList<PromptBuiltInOnlyDto> BuiltInOnly => _inner.BuiltInOnly;

        public PromptFacts Facts(PromptKey key) => _inner.Facts(key);

        public string Text(PromptKey key) => _inner.Text(key);

        public IReadOnlyList<PromptFile> Files(PromptKey key) => key == PromptKey.Fix ? FixFiles : _inner.Files(key);

        public string Hash(PromptKey key) => PromptHash.Of(Text(key), Files(key));
    }
}
