using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.WebApi.Tests.Sprints.Api;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Design;

// GET api/projects/{id}/design/system and the two POST routes, over a project of the test's own with a repository set.
[TestFixture]
public class DesignSystemApiTests : ApiFixture
{
    private const string RepoUrl = "https://github.com/acme/aurora";
    private const string Sha = "0123abcd0123abcd0123abcd0123abcd0123abcd";

    private static readonly JsonSerializerOptions Options = SprintWire.Options;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddScoped<IDesignCheckStories, StubCheckStories>();
        services.AddFakeCodeHost();
    };

    private async Task<ArrangedProject> ArrangeAsync(bool designOn = true, string? repoUrl = RepoUrl, string? branch = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        await connection.ExecuteAsync("UPDATE project SET repo_url = @repoUrl, repo_base_branch = @branch WHERE id = @id", new { id = project.Id, repoUrl, branch });
        return project;
    }

    private Task SaveAsync(DesignSystemRow row) => Host.Services.GetRequiredService<DesignSystemRows>().SaveAsync(row);

    private static DesignSystemRow Row(Guid projectId, DesignSystemStatus status, string repoUrl = RepoUrl, DesignReading? reading = null, string? problem = null)
    {
        var now = TimeProvider.System.GetUtcNow();
        return new DesignSystemRow(
            projectId, repoUrl, "main", status, problem, problem is null ? null : Sha, Sha, reading is null ? null : Sha, now.AddDays(-2), now.AddMinutes(-4), reading,
            reading is null ? null : DesignRules.Version, now.AddMinutes(6), null);
    }

    private static DesignSystemDto Fixture()
        => JsonSerializer.Deserialize<DesignSystemDto>(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "design", "design-system.json")), Options)!;

    private static DesignReading ReadingOf(DesignSystemDetailDto d) => new(
        d.Name, d.Look, d.Tier, 2, d.Roles, d.Scales, d.FontBody, d.FontMono, d.Logos,
        [.. d.Tiers.SelectMany(t => t.Checks).Select(c => new DesignCheckResult(c.Id, c.State, c.Found))],
        "design/tokens.css", d.TokensCss, "design/README.md", "# Aurora", ["design/screens"]);

    private static string Url(ArrangedProject project, string tail = "") => $"api/projects/{project.Id}/design/system{tail}";

    [Test]
    public async Task DesignSystem_WhenNoRepository_ShouldAnswerNoRepository()
    {
        var project = await ArrangeAsync(repoUrl: null);

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        (design.Status, design.Source!, design.System!).ShouldBe((DesignSystemStatus.NoRepository, null, null));
    }

    [Test]
    public async Task DesignSystem_WhenNoRow_ShouldBeNotReadWithTheSource()
    {
        var project = await ArrangeAsync(branch: "release");

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        design.Status.ShouldBe(DesignSystemStatus.NotRead);
        design.Source!.ShouldBe(new DesignSourceDto(
            "acme/aurora", RepoUrl, "release", "design/design-system.json", $"{RepoUrl}/blob/release/design/design-system.json", null, null, null, null));
    }

    [Test]
    public async Task DesignSystem_WhenTheRowIsForAnotherRepository_ShouldBeNotRead()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.NoManifest, repoUrl: "https://github.com/acme/other"));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        (design.Status, design.SetupPrompt).ShouldBe((DesignSystemStatus.NotRead, null));
    }

    [Test]
    public async Task DesignSystem_WhenUnreadable_ShouldHaveNothingElse()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Unreadable));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        (design.Status, design.Problem!, design.SetupPrompt, design.System!).ShouldBe((DesignSystemStatus.Unreadable, null, null, null));
        design.Source!.ReadLabel.ShouldBe("4m ago");
    }

    [Test]
    public async Task DesignSystem_WhenTheBranchHasSpacesAround_ShouldMatchTheRowAndShowTheTrimmedBranch()
    {
        var project = await ArrangeAsync(branch: " main ");
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: ReadingOf(Fixture().System!)));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        (design.Status, design.Source!.Branch).ShouldBe((DesignSystemStatus.Ok, "main"));
    }

    [Test]
    public async Task DesignSystem_WhenUnreadableWithAReading_ShouldKeepTheLastGoodSystem()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Unreadable, reading: ReadingOf(Fixture().System!)));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        (design.Status, design.Problem!, design.SetupPrompt!).ShouldBe((DesignSystemStatus.Unreadable, null, null));
        (design.System!.Name, design.Source!.Sha).ShouldBe(("Aurora", "0123abcd"));
    }

    [Test]
    public async Task DesignSystem_WhenNoManifest_ShouldCarryTheSetupPrompt()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.NoManifest));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        design.Status.ShouldBe(DesignSystemStatus.NoManifest);
        design.SetupPrompt.ShouldStartWith("Add a design system manifest to this repo. Follow the ShipLean design system standard (");
        design.SetupPrompt.ShouldEndWith("Finish by listing which DS1 checks still fail.");
    }

    [Test]
    public async Task DesignSystem_WhenBroken_ShouldCarryTheProblemAndTheFixPrompt()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Broken, problem: "has a JSON error on line 18"));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        design.Problem!.ShouldBe(new DesignProblemDto(
            "design/design-system.json on main at 0123abcd has a JSON error on line 18.", "0123abcd", $"{RepoUrl}/blob/{Sha}/design/design-system.json"));
        design.SetupPrompt.ShouldBe($"Fix design/design-system.json in acme/aurora: it has a JSON error on line 18. Follow {DesignRules.StandardUrl}.");
        design.System!.ShouldBeNull();
    }

    [Test]
    public async Task DesignSystem_WhenOk_ShouldMatchTheFixtureShape()
    {
        var project = await ArrangeAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET key = 'AUR' WHERE id = @id", new { id = project.Id });
        }

        var expected = Fixture();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: ReadingOf(expected.System!)));

        var actual = await Api.GetAsync<DesignSystemDto>(Url(project));

        var withLabels = expected with { Source = expected.Source! with { CommittedLabel = actual.Source!.CommittedLabel, ReadLabel = actual.Source.ReadLabel } };
        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(actual, Options), JsonSerializer.SerializeToNode(withLabels, Options)).ShouldBeTrue();
        actual.Source.ReadLabel.ShouldBe("4m ago");
    }

    [Test]
    public async Task DesignSystem_WhenStale_ShouldCarryTheProblemAndTheSystem()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Stale, reading: ReadingOf(Fixture().System!), problem: "names no tokens file"));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        design.Problem!.Message.ShouldBe("design/design-system.json on main at 0123abcd names no tokens file.");
        (design.Status, design.System!.Name, design.SetupPrompt).ShouldBe((DesignSystemStatus.Stale, "Aurora", null));
    }

    [Test]
    public async Task DesignSystem_WhenTheFirstIncompleteTierHasFailures_ShouldSayOnlyThat()
    {
        var project = await ArrangeAsync();
        var system = Fixture().System!;
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: ReadingOf(system) with { Tier = 0 }));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        var detail = design.System!;
        (detail.TierLabel, detail.Headline).ShouldBe(("Below DS1", "1 check fails before it reaches DS2."));
        var failing = detail.Tiers.SelectMany(t => t.Checks).Single(c => c.State == DesignCheckState.Fail);
        (failing.Id, failing.StoryKey, failing.FixPrompt).ShouldBe((
            "2.3", "AUR-12",
            $"Fix a design system check in acme/aurora. Check 2.3 Both themes fails: {failing.Found}. The rule: Every screenshot has a light and a dark picture. The standard is {DesignRules.StandardUrl}. Don't rename tokens, and don't change how any screen looks unless the rule asks for it. Open a pull request."));
    }

    [Test]
    public async Task DesignSystem_WhenTheFirstIncompleteTierHasFailuresAndGaps_ShouldSayBoth()
    {
        var project = await ArrangeAsync();
        var reading = ReadingOf(Fixture().System!);
        var checks = reading.Checks.Select(c => c.Id == "2.1" ? c with { State = DesignCheckState.NotReported } : c).ToList();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: reading with { Checks = checks }));

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        var ds2 = design.System!.Tiers.Single(t => t.Id == "DS2").Checks;
        (ds2.Count(c => c.State == DesignCheckState.Fail), ds2.Count(c => c.State == DesignCheckState.NotReported)).ShouldBe((1, 1));
        design.System.Headline.ShouldBe("1 check fails and 1 isn’t reported before it reaches DS2.");
    }

    [Test]
    public async Task DesignSystem_WhenTheAddressIsRefused_ShouldStillAnswerWithTheRawAddress()
    {
        var project = await ArrangeAsync(repoUrl: "https://git.example.org/acme/aurora");

        var design = await Api.GetAsync<DesignSystemDto>(Url(project));

        design.Status.ShouldBe(DesignSystemStatus.NotRead);
        (design.Source!.Repo, design.Source.RepoUrl).ShouldBe(("https://git.example.org/acme/aurora", "https://git.example.org/acme/aurora"));
    }

    [Test]
    public async Task DesignSystem_WhenOff_ShouldBeDesignDisabled()
    {
        var project = await ArrangeAsync(designOn: false);

        using var get = await Api.GetAsync(Url(project));
        using var read = await Api.PostJsonAsync(Url(project, "/read"));
        using var story = await Api.PostJsonAsync(Url(project, "/checks/2.3/story"));

        (await ApiClient.ReadApiErrorAsync(get, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
        (await ApiClient.ReadApiErrorAsync(read, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
        (await ApiClient.ReadApiErrorAsync(story, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
    }

    [Test]
    public async Task DesignSystem_WhenNotAMember_ShouldBeNotFound()
    {
        var project = await ArrangeAsync(designOn: false);

        using var response = await Api.ActingAs(TestUser.Priya).GetAsync(Url(project));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task ReadSystem_WhenCalled_ShouldAnswerTheSystemAfterReading()
    {
        // acme/secret: the fake host refuses it, so the answer needs neither the network nor the engine.
        var project = await ArrangeAsync(repoUrl: "https://github.com/acme/secret");

        using var response = await Api.PostJsonAsync(Url(project, "/read"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<DesignSystemDto>(Options))!.Status.ShouldBe(DesignSystemStatus.Unreadable);
    }

    [Test]
    public async Task AddStory_WhenTheCheckIsUnknown_ShouldBeNotFound()
    {
        var project = await ArrangeAsync();

        using var response = await Api.PostJsonAsync(Url(project, "/checks/9.9/story"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task AddStory_WhenTheCheckDoesNotFail_ShouldBeConflict()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: ReadingOf(Fixture().System!)));

        using var response = await Api.PostJsonAsync(Url(project, "/checks/1.1/story"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task AddStory_WhenTheCheckFails_ShouldAnswerTheStoryKey()
    {
        var project = await ArrangeAsync();
        await SaveAsync(Row(project.Id, DesignSystemStatus.Ok, reading: ReadingOf(Fixture().System!)));

        using var response = await Api.PostJsonAsync(Url(project, "/checks/2.3/story"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<DesignCheckStoryDto>(Options))!.Key.ShouldBe("AUR-13");
    }

    private sealed class StubCheckStories : IDesignCheckStories
    {
        public Task<IReadOnlyDictionary<string, string>> OpenAsync(Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string> { ["2.3"] = "AUR-12" });

        public Task<string> AddAsync(Guid projectId, DesignCheckDto check, string repo, CancellationToken cancellationToken = default) => Task.FromResult("AUR-13");
    }
}
