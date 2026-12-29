using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.AgentDispatch;

// GET api/instance/agent-runs and api/instance/agent-runs/{id}. Joel is an instance admin. Each test starts its runs on a connection of
// its own and filters by it, so the runs of the other tests don't show.
[TestFixture]
public class AgentRunsTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<AgentRunsDto> ListAsync(Guid connection, string query = "")
        => (await Api.Http.GetFromJsonAsync<AgentRunsDto>($"api/instance/agent-runs?connectionId={connection}{query}", Wire))!;

    // A project Joel has the given role in, or is not in at all.
    private static Task<ArrangedProject> ProjectAsync(NpgsqlConnection database, ProjectRole? joel)
        => joel is { } role ? ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, role)) : ArrangedProject.CreateAsync(database, (SeedIds.Users.Mei, ProjectRole.Admin));

    private static async Task<Guid> ItemAsync(NpgsqlConnection database, ArrangedProject project, string title)
        => await new WorkItemBuilder(project.Id).WithTitle(title).WithState(project.State(WorkItemTypeId.Story, "New")).InsertAsync(database);

    [Test]
    public async Task List_WhenRunsAreOfEveryKind_ShouldListThemNewestFirstWithTheirSubjects()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, ProjectRole.Admin);
        var item = await ItemAsync(database, project, "Save a card");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        var at = TimeProvider.System.GetUtcNow().AddHours(-1);
        var work = await new AgentSessionSeeds(item, relay).WithCreatedAt(at).WithEndReason("completed").InsertAsync(database);
        var demo = await new AgentSessionSeeds(item, relay).WithCreatedAt(at.AddMinutes(1)).WithEndReason("completed").InsertAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET mode = 'demo' WHERE id = @demo", new { demo });
        var design = await new AgentSessionSeeds(item, relay).WithCreatedAt(at.AddMinutes(2)).WithEndReason("completed").InsertAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET mode = 'design', design_name = 'card.html' WHERE id = @design", new { design });
        var ritual = await new RitualSeeds(project.Id).WithName("Weekly check").InsertAsync(database);
        var (run, session) = await RitualSeeds.InsertStartedRunAsync(database, ritual, relay, "completed");

        var list = await ListAsync(relay);

        list.Total.ShouldBe(4);
        list.NextBefore.ShouldBeNull();
        list.Runs.Select(r => (r.Id, r.Mode)).ShouldBe([(session, "ritual"), (design, "design"), (demo, "demo"), (work, "implement")]);
        list.Runs[0].Subject.ShouldBe(new AgentRunSubjectDto("Weekly check", null, null, ritual, run));
        list.Runs[1].Subject.ShouldBe(new AgentRunSubjectDto("Save a card", $"{project.Key}-1", "card.html", null, null));
        list.Runs[3].ProjectKey.ShouldBe(project.Key);
        list.Runs[3].TookLabel.ShouldBe("under 1 min");
        (await ListAsync(relay, "&mode=demo")).Runs.ShouldHaveSingleItem().Id.ShouldBe(demo);
    }

    [Test]
    public async Task List_WhenThereAreMoreThanAPage_ShouldPageWithoutGapsOrRepeats()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, ProjectRole.Member);
        var item = await ItemAsync(database, project, "Busy item");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        // Runs that share a start time, so the page boundary falls between two of them.
        var at = TimeProvider.System.GetUtcNow().AddHours(-1);
        for (var i = 0; i < 53; i++)
        {
            await new AgentSessionSeeds(item, relay).WithCreatedAt(at).InsertAsync(database);
        }

        var first = await ListAsync(relay);
        var second = await ListAsync(relay, $"&before={first.NextBefore}");

        (first.Runs.Count, first.Total).ShouldBe((50, 53));
        (second.Runs.Count, second.Total, second.NextBefore).ShouldBe((3, 53, null));
        first.Runs.Concat(second.Runs).Select(r => r.Id).Distinct().Count().ShouldBe(53);
    }

    [Test]
    public async Task List_WhenSearched_ShouldMatchEveryWordOverTitleKeyErrorAndRunId()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, ProjectRole.Admin);
        var item = await ItemAsync(database, project, "Save 100% of cards");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        var failed = await new AgentSessionSeeds(item, relay).WithState("failed").WithEndReason("agentError").WithEndDetail("ffmpeg is missing").InsertAsync(database);
        var done = await new AgentSessionSeeds(item, relay).WithEndReason("completed").InsertAsync(database);

        async Task<Guid[]> FoundAsync(string words) => [.. (await ListAsync(relay, $"&words={Uri.EscapeDataString(words)}")).Runs.Select(r => r.Id)];

        (await FoundAsync("CARDS FFMPEG")).ShouldBe([failed]);
        (await FoundAsync($"{project.Key}-1")).ShouldBe([done, failed], ignoreOrder: true);
        (await FoundAsync(done.ToString())).ShouldBe([done]);
        (await FoundAsync("100%")).Length.ShouldBe(2);
        (await FoundAsync("1%0")).ShouldBeEmpty();
        (await FoundAsync("ffmpeg nowhere")).ShouldBeEmpty();
        (await ListAsync(relay, "&state=failed")).Runs.ShouldHaveSingleItem().Id.ShouldBe(failed);
    }

    [Test]
    public async Task List_WhenTheAdminIsNotInTheProject_ShouldHideWhatTheRunIsAboutAndNotSearchIt()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, null);
        var item = await ItemAsync(database, project, "Secret plan");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        var id = await new AgentSessionSeeds(item, relay).WithState("failed").WithEndReason("agentError").WithEndDetail("Secret failure").InsertAsync(database);

        var run = (await ListAsync(relay)).Runs.ShouldHaveSingleItem();

        (run.Id, run.ProjectKey, run.State).ShouldBe((id, project.Key, "failed"));
        run.Subject.ShouldBeNull();
        run.Text.ShouldBeNull();
        (await ListAsync(relay, "&words=secret")).Total.ShouldBe(0);
        using var opened = await Api.GetAsync($"api/instance/agent-runs/{id}");
        (await ApiClient.ReadApiErrorAsync(opened, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    // A failed delivery's error can name the relay's host: project admins only, in the text and in the search.
    [TestCase(ProjectRole.Member, false)]
    [TestCase(ProjectRole.Admin, true)]
    public async Task List_WhenADeliveryFailed_ShouldShowAndSearchTheErrorOnlyForAProjectAdmin(ProjectRole role, bool visible)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, role);
        var item = await ItemAsync(database, project, "Any item");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        await new AgentSessionSeeds(item, relay).WithState("failed").WithEndReason("deliveryFailed").WithEndDetail("relay-host.internal refused").InsertAsync(database);

        (await ListAsync(relay)).Runs.ShouldHaveSingleItem().Text!.Contains("relay-host.internal", StringComparison.Ordinal).ShouldBe(visible);
        (await ListAsync(relay, "&words=relay-host.internal")).Total.ShouldBe(visible ? 1 : 0);
    }

    [Test]
    public async Task Get_WhenTheRunIsADesigns_ShouldAnswerWithItsActivities()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ProjectAsync(database, ProjectRole.Member);
        var item = await ItemAsync(database, project, "Checkout");
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        var id = await new AgentSessionSeeds(item, relay).WithEndReason("completed").InsertAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET mode = 'design', design_name = 'a.html' WHERE id = @id", new { id });
        await database.ExecuteAsync(
            "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (gen_random_uuid(), @id, 'response', 'Drew it.', now())", new { id });

        var session = await Api.Http.GetFromJsonAsync<AgentSessionDto>($"api/instance/agent-runs/{id}", Wire);

        session!.Id.ShouldBe(id);
        session.Activities.ShouldHaveSingleItem().Body.ShouldBe("Drew it.");
        session.EndText.ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task Get_WhenThereIsNoSuchRun_ShouldBeNotFound()
    {
        using var response = await Api.GetAsync($"api/instance/agent-runs/{Guid.NewGuid()}");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCase("mode=nonsense", "mode")]
    [TestCase("state=nonsense", "state")]
    public async Task List_WhenAFilterIsUnknown_ShouldBeAValidationErrorNamingIt(string query, string field)
    {
        using var response = await Api.GetAsync($"api/instance/agent-runs?{query}");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe(field);
    }
}
