using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Design;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// design_system as Joel, over a project of the test's own with the rows arranged through DesignSystemRows.
[TestFixture]
public class DesignSystemToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ArrangeAsync(DesignSystemStatus? status, DesignReading? reading = null, string? repoUrl = DesignCheckStoryRows.RepoUrl, string? problem = null, bool designOn = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        await DesignCheckStoryRows.SetRepositoryAsync(connection, project.Id, repoUrl);
        if (status is { } s)
        {
            await DesignCheckStoryRows.SaveAsync(Host.Services, project.Id, s, reading, problem);
        }

        return project;
    }

    private async Task<McpReply> CallAsync(ArrangedProject project, string extra = "")
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "design_system", $$"""{"project":"{{project.Key}}"{{extra}}}""");

    private async Task<JsonElement> AnswerAsync(ArrangedProject project, string extra = "")
    {
        var reply = await CallAsync(project, extra);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    [TestCase("git@github.com:acme/aurora.git")]
    [TestCase("https://github.com/acme/aurora")]
    public async Task DesignSystem_WhenTheSameRepositoryInAnyForm_ShouldGivePathsAndNoCss(string repo)
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());

        var answer = await AnswerAsync(project, $$""","repo":"{{repo}}" """);

        answer.GetProperty("tier_label").GetString().ShouldBe("DS2 Reference");
        answer.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("path").GetString()).ShouldContain("design/tokens.css");
        answer.GetProperty("failing_checks").EnumerateArray().Select(c => c.GetProperty("id").GetString()).ShouldBe(["2.3"]);
        answer.GetProperty("contents").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task DesignSystem_WhenAnotherRepository_ShouldGiveTheContents()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());

        var answer = await AnswerAsync(project, ""","repo":"git@github.com:acme/other.git" """);

        var contents = answer.GetProperty("contents");
        contents.GetProperty("tokens_css").GetString()!.ShouldContain("--brand");
        contents.GetProperty("roles")[0].GetProperty("role").GetString().ShouldBe("brand");
        contents.GetProperty("readme").GetString()!.ShouldContain("Use the tokens.");
    }

    [Test]
    public async Task DesignSystem_WhenTheRepositoryDoesNotParse_ShouldCountAsAnotherRepository()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());

        var answer = await AnswerAsync(project, ""","repo":"not a repository" """);

        answer.GetProperty("contents").ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Test]
    public async Task DesignSystem_WhenContentsTrueForTheSameRepository_ShouldGiveTheContents()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());

        var answer = await AnswerAsync(project, ""","repo":"https://github.com/acme/aurora","contents":true""");

        answer.GetProperty("contents").GetProperty("tokens_css").GetString()!.ShouldContain("--brand");
    }

    [Test]
    public async Task DesignSystem_WhenTheReadmeIsOver8Kb_ShouldGiveItsStartAndHeadings()
    {
        var readme = "# Aurora\n\n## Colour\n\n" + new string('x', 9000) + "\n\n## Type\n\nmore";
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading(readme));

        var contents = (await AnswerAsync(project, ""","contents":true""")).GetProperty("contents");

        contents.GetProperty("readme_truncated").GetBoolean().ShouldBeTrue();
        contents.GetProperty("readme").GetString()!.Length.ShouldBe(8 * 1024);
        contents.GetProperty("readme_headings").EnumerateArray().Select(h => h.GetString()).ShouldBe(["# Aurora", "## Colour", "## Type"]);
    }

    [Test]
    public async Task DesignSystem_WhenTheCopyIsStale_ShouldSayAndKeepTheDesignSystem()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Stale, DesignCheckStoryRows.Reading(), problem: "has a JSON error on line 18");

        var answer = await AnswerAsync(project);

        (answer.GetProperty("status").GetString(), answer.GetProperty("stale").GetBoolean()).ShouldBe(("stale", true));
        answer.GetProperty("message").GetString()!.ShouldContain("has a JSON error on line 18");
        answer.GetProperty("name").GetString().ShouldBe("Aurora");
    }

    [Test]
    public async Task DesignSystem_WhenUnreadableWithALastReading_ShouldAnswerTheDesignSystemAndSayItCantBeReached()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Unreadable, DesignCheckStoryRows.Reading());

        var answer = await AnswerAsync(project);

        (answer.GetProperty("status").GetString(), answer.GetProperty("unreachable").GetBoolean()).ShouldBe(("unreadable", true));
        answer.GetProperty("message").GetString()!.ShouldContain("can't reach the repository");
        (answer.GetProperty("name").GetString(), answer.GetProperty("tier_label").GetString()).ShouldBe(("Aurora", "DS2 Reference"));
        answer.GetProperty("failing_checks").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task DesignSystem_WhenNoRepository_ShouldSayWhy()
    {
        var project = await ArrangeAsync(null, repoUrl: null);

        var answer = await AnswerAsync(project);

        answer.GetProperty("status").GetString().ShouldBe("noRepository");
        answer.GetProperty("message").GetString()!.ShouldContain("no repository");
    }

    [Test]
    public async Task DesignSystem_WhenNotReadYet_ShouldSayWhy()
    {
        var project = await ArrangeAsync(null);

        var answer = await AnswerAsync(project);

        answer.GetProperty("status").GetString().ShouldBe("notRead");
        answer.GetProperty("message").GetString()!.ShouldContain("hasn't read");
    }

    [Test]
    public async Task DesignSystem_WhenNoManifest_ShouldGiveTheSetupPrompt()
    {
        var project = await ArrangeAsync(DesignSystemStatus.NoManifest, null);

        var answer = await AnswerAsync(project);

        answer.GetProperty("status").GetString().ShouldBe("noManifest");
        answer.GetProperty("setup_prompt").GetString()!.ShouldContain(DesignRules.ManifestPath);
    }

    [Test]
    public async Task DesignSystem_WhenBrokenWithNoReading_ShouldSayWhyAndGiveTheSetupPrompt()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Broken, null, problem: "has a JSON error on line 18");

        var answer = await AnswerAsync(project);

        answer.GetProperty("status").GetString().ShouldBe("broken");
        answer.GetProperty("message").GetString()!.ShouldContain("has a JSON error on line 18");
        answer.GetProperty("setup_prompt").GetString().ShouldBe($"Fix {DesignRules.ManifestPath} in acme/aurora: it has a JSON error on line 18. Follow {DesignRules.StandardUrl}.");
    }

    [Test]
    public async Task DesignSystem_WhenUnreadableWithNoReading_ShouldSayWhy()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Unreadable, null);

        var answer = await AnswerAsync(project);

        answer.GetProperty("status").GetString().ShouldBe("unreadable");
        answer.GetProperty("message").GetString()!.ShouldContain("can't reach the repository");
        answer.GetProperty("name").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task DesignSystem_WhenDesignOff_ShouldBeDesignDisabled()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading(), designOn: false);

        var reply = await CallAsync(project);

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignDisabled);
    }

    [Test]
    public async Task DesignSystem_WhenCalled_ShouldRecordTheFetchedEvent()
    {
        var project = await ArrangeAsync(DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());
        Recorder.Clear();

        await AnswerAsync(project);

        Recorder.Events.Count(e => e.Name == UsageEventNames.DesignSystemFetched).ShouldBe(1);
    }
}
