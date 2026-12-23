using System.Text.Json.Nodes;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Settings;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Rituals;

// create_ritual with the real schedule service: a preview writes nothing, an apply saves once, and the refusals are the New ritual page's.
[TestFixture]
public class CreateRitualToolTests : SettingsToolFixture
{
    private const string Tool = "create_ritual";
    private const string Mondays = """{"kind":"days_of_week","time":"17:00","days":["Monday"]}""";

    private sealed record Stored(string Name, string Prompt, string Cron, Guid? ConnectionId, bool Enabled, bool Due, Guid SavedBy);

    [OneTimeSetUp]
    public async Task PutJoelInBangkok()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE app_user SET time_zone = 'Asia/Bangkok' WHERE id = @id", new { id = SeedIds.Users.Joel });
    }

    private async Task<ArrangedProject> RitualProjectAsync()
    {
        var project = await ProjectAsync();
        await using var database = await OpenDatabaseAsync();
        await ProjectRituals.SetEnabledAsync(database, project.Id);
        return project;
    }

    private async Task<(Guid Id, string Name)> ConnectionAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var id = await AgentSessionSeeds.InsertConnectionAsync(database);
        return (id, await database.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @id", new { id }));
    }

    private async Task<IReadOnlyList<Stored>> StoredAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<Stored>(
            """
            SELECT name AS Name, prompt AS Prompt, cron AS Cron, connection_id AS ConnectionId, enabled AS Enabled, next_due_at IS NOT NULL AS Due, saved_by AS SavedBy
            FROM ritual WHERE project_id = @id
            """,
            new { id = project.Id })];
    }

    private static string Arguments(string name = "Weekly clean-up", string prompt = "Tidy the backlog.", string schedule = Mondays, string? connection = null, bool? enabled = null)
    {
        var json = new JsonObject { ["name"] = name, ["prompt"] = prompt, ["schedule"] = JsonNode.Parse(schedule) };
        if (connection is not null)
        {
            json["agent_connection"] = connection;
        }

        if (enabled is { } on)
        {
            json["enabled"] = on;
        }

        return json.ToJsonString();
    }

    [Test]
    public async Task Create_WhenPreviewedThenApplied_ShouldSaveItInUtcAsTheCaller()
    {
        var project = await RitualProjectAsync();
        var connection = await ConnectionAsync();
        var arguments = Arguments(connection: connection.Name);

        var preview = await OkAsync(Tool, project, arguments);
        var before = await StoredAsync(project);
        var applied = await OkAsync(Tool, project, arguments, plan: preview.GetProperty("plan").GetString());

        before.ShouldBeEmpty();
        (preview.GetProperty("cron").GetString(), preview.GetProperty("zone").GetString()).ShouldBe(("0 10 * * 1", "Bangkok"));
        var next = preview.GetProperty("next_runs")[0];
        next.GetProperty("local").GetString().ShouldNotBeNull().ShouldContain("17:00");
        next.GetProperty("utc").GetString().ShouldNotBeNull().ShouldContain("10:00");
        (await StoredAsync(project)).ShouldBe([new Stored("Weekly clean-up", "Tidy the backlog.", "0 10 * * 1", connection.Id, true, true, SeedIds.Users.Joel)]);
        applied.GetProperty("applied").GetBoolean().ShouldBeTrue();
        applied.GetProperty("open_url").GetString().ShouldNotBeNull().ShouldEndWith($"/p/{project.Key}/rituals/{applied.GetProperty("id").GetString()}");
        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.RitualSaved && e.ProjectId == project.Id, Wait);
        saved.Surface.ShouldBe(UsageSurface.Mcp);
    }

    [Test]
    public async Task Create_WhenSwitchedOff_ShouldSaveItWithNoDueTime()
    {
        var project = await RitualProjectAsync();
        var arguments = Arguments(enabled: false);

        await OkAsync(Tool, project, arguments, plan: await PlanAsync(Tool, project, arguments));

        var stored = (await StoredAsync(project)).ShouldHaveSingleItem();
        (stored.Enabled, stored.Due, stored.ConnectionId).ShouldBe((false, false, null));
    }

    // An agent that lost the answer sends the same apply again.
    [Test]
    public async Task Create_WhenTheSamePlanIsAppliedTwice_ShouldSaveOne()
    {
        var project = await RitualProjectAsync();
        var plan = await PlanAsync(Tool, project, Arguments());
        await OkAsync(Tool, project, Arguments(), plan: plan);

        Error(await CallAsync(Tool, project, Arguments(), plan: plan)).Code.ShouldBe(ApiErrorCodes.Conflict);

        (await StoredAsync(project)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Create_WhenArgumentsChangedSinceThePreview_ShouldRefuse()
    {
        var project = await RitualProjectAsync();
        var plan = await PlanAsync(Tool, project, Arguments());

        var error = Error(await CallAsync(Tool, project, Arguments(prompt: "Something else."), plan: plan));

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "plan"));
        (await StoredAsync(project)).ShouldBeEmpty();
    }

    // The member holds a real admin's plan, so only the role can refuse the apply.
    [Test]
    public async Task Create_WhenNotAdmin_ShouldRefusePreviewAndApply()
    {
        var project = await RitualProjectAsync();
        var plan = await PlanAsync(Tool, project, Arguments());

        Error(await CallAsync(Tool, project, Arguments(), TestUser.Priya)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        Error(await CallAsync(Tool, project, Arguments(), TestUser.Priya, plan)).Code.ShouldBe(ApiErrorCodes.Forbidden);

        (await StoredAsync(project)).ShouldBeEmpty();
    }

    [Test]
    public async Task Create_WhenRitualsIsOff_ShouldRefuse()
    {
        var project = await ProjectAsync();

        Error(await CallAsync(Tool, project, Arguments())).Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
    }

    private static IEnumerable<TestCaseData> OverTheLimits()
    {
        yield return new TestCaseData(Arguments(name: " "), "name").SetArgDisplayNames("blank name");
        yield return new TestCaseData(Arguments(name: new string('n', 201)), "name").SetArgDisplayNames("long name");
        yield return new TestCaseData(Arguments(prompt: " "), "prompt").SetArgDisplayNames("blank prompt");
        yield return new TestCaseData(Arguments(prompt: new string('p', 20_001)), "prompt").SetArgDisplayNames("long prompt");
        yield return new TestCaseData(Arguments(schedule: """{"kind":"custom","cron":"*/5 * * * *"}"""), "schedule").SetArgDisplayNames("more than hourly");
        yield return new TestCaseData(Arguments(schedule: """{"kind":"days_of_week","time":"17:00"}"""), "schedule").SetArgDisplayNames("no days");
        yield return new TestCaseData(Arguments(schedule: """{"kind":"monthly","time":"17:00","day_of_month":28}"""), "schedule").SetArgDisplayNames("day 28");
        yield return new TestCaseData(Arguments(schedule: """{"kind":"weekly","time":"17:00"}"""), "schedule.kind").SetArgDisplayNames("unknown kind");
        yield return new TestCaseData(Arguments(schedule: """{"kind":"days_of_week","time":"17:00","days":["Funday"]}"""), "schedule.days").SetArgDisplayNames("unknown day");
    }

    [TestCaseSource(nameof(OverTheLimits))]
    public async Task Create_WhenOverALimit_ShouldRefuseThePreview(string arguments, string field)
    {
        var project = await RitualProjectAsync();

        var error = Error(await CallAsync(Tool, project, arguments));

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, field));
    }

    [Test]
    public async Task Create_WhenConnectionIsUnknown_ShouldRefuse()
    {
        var project = await RitualProjectAsync();

        Error(await CallAsync(Tool, project, Arguments(connection: "no such relay"))).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Preview_WhenNameIsTakenAndNoConnection_ShouldSaySo()
    {
        var project = await RitualProjectAsync();
        await OkAsync(Tool, project, Arguments(), plan: await PlanAsync(Tool, project, Arguments()));

        var notes = (await OkAsync(Tool, project, Arguments())).GetProperty("notes").EnumerateArray().Select(note => note.GetString()!).ToList();

        notes.Count.ShouldBe(2);
        notes[0].ShouldContain("no agent connection");
        notes[1].ShouldContain("already has a ritual named");
    }
}
