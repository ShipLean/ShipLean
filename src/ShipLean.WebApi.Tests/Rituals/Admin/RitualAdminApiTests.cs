using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Rituals;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Rituals.Admin;

// The real admin service over HTTP, with the schedule service replaced by its fake. Every test has a project of its own: Joel and Priya are
// its admins, Mei a member and Kai is outside it; Rituals is on and the project has a live agent connection.
[TestFixture]
public class RitualAdminApiTests : ApiFixture
{
    private const string DefaultCron = "0 19 * * 0-4";
    private const string OtherCron = "30 5 * * 1";

    private readonly FakeRitualSchedules _schedules = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.Replace(ServiceDescriptor.Singleton<IRitualSchedules>(_schedules));

    private sealed record Arranged(Guid ProjectId, Guid ConnectionId);

    private sealed record Stored(string Name, string Prompt, string Cron, Guid? ConnectionId, bool Enabled, DateTimeOffset? NextDueAt, Guid SavedBy, DateTimeOffset SavedAt, DateTimeOffset CreatedAt);

    [SetUp]
    public void ArrangeSchedules()
    {
        _schedules.OnPreview = (_, now, _) => new RitualSchedulePreview(null, DefaultCron, "Weekdays at 02:00", [now.AddHours(1), now.AddHours(25)]);
        _schedules.OnRead = (cron, _, _) => new RitualSchedule(RitualScheduleKind.Custom, null, null, null, null, cron);
    }

    private async Task<Arranged> ArrangeAsync(bool ritualsOn = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Admin), (SeedIds.Users.Mei, ProjectRole.Member));
        if (ritualsOn)
        {
            await ProjectRituals.SetEnabledAsync(connection, project.Id);
        }

        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE project SET agent_connection_id = @connectionId WHERE id = @id", new { connectionId, id = project.Id });
        return new Arranged(project.Id, connectionId);
    }

    private static string Url(Guid projectId, string path = "") => $"api/projects/{projectId}/rituals{path}";

    private static JsonObject Body(string name = "Nightly check", string prompt = "Check the packages.", Guid? connectionId = null, bool enabled = true) => new()
    {
        ["name"] = name,
        ["prompt"] = prompt,
        ["schedule"] = new JsonObject { ["kind"] = "daysOfWeek", ["time"] = "02:00", ["days"] = new JsonArray(1, 2, 3, 4, 5), ["dayOfMonth"] = null, ["everyHours"] = null, ["cron"] = null },
        ["connectionId"] = connectionId,
        ["enabled"] = enabled,
    };

    private async Task<Guid> CreateAsync(Guid projectId, JsonObject body, ApiClient? api = null)
    {
        using var response = await (api ?? Api).PostJsonAsync(Url(projectId), body);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return Guid.Parse(JsonNode.Parse(text)!["id"]!.GetValue<string>());
    }

    private async Task<Stored> StoredAsync(Guid ritualId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<Stored>(
            "SELECT name AS Name, prompt AS Prompt, cron AS Cron, connection_id AS ConnectionId, enabled AS Enabled, next_due_at AS NextDueAt, saved_by AS SavedBy, saved_at AS SavedAt, created_at AS CreatedAt FROM ritual WHERE id = @ritualId",
            new { ritualId });
    }

    private async Task<DateTimeOffset> DatabaseNowAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<DateTimeOffset>("SELECT clock_timestamp()");
    }

    // A whole-second time five days ahead: what a ritual that is on and not due soon holds, and exact in the column.
    private async Task<DateTimeOffset> LaterAsync() => DateTimeOffset.FromUnixTimeSeconds((await DatabaseNowAsync()).ToUnixTimeSeconds()).AddDays(5);

    private async Task<Guid> SeedAsync(Guid projectId, Action<RitualSeeds>? configure = null)
    {
        var seeds = new RitualSeeds(projectId).WithCron(DefaultCron);
        configure?.Invoke(seeds);
        await using var connection = await OpenDatabaseAsync();
        return await seeds.InsertAsync(connection);
    }

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            return await ApiClient.ReadApiErrorAsync(response, status);
        }
    }

    [Test]
    public async Task Create_WhenAdminSaves_ShouldStoreItAndTheFormReadsItBack()
    {
        var project = await ArrangeAsync();

        var id = await CreateAsync(project.ProjectId, Body("Nightly dependency check", "Check the packages."));

        using var response = await Api.GetAsync(Url(project.ProjectId, $"/form?ritualId={id}"));
        var form = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var stored = await StoredAsync(id);
        var ritual = form["ritual"]!;
        (response.StatusCode, ritual["id"]!.GetValue<string>(), ritual["name"]!.GetValue<string>(), ritual["prompt"]!.GetValue<string>(), ritual["connectionId"], ritual["enabled"]!.GetValue<bool>())
            .ShouldBe((HttpStatusCode.OK, id.ToString(), "Nightly dependency check", "Check the packages.", null, true));
        (ritual["schedule"]!["kind"]!.GetValue<string>(), ritual["schedule"]!["cron"]!.GetValue<string>()).ShouldBe(("custom", DefaultCron));
        (stored.Cron, stored.SavedBy, stored.Enabled, stored.NextDueAt is not null, stored.CreatedAt <= stored.SavedAt).ShouldBe((DefaultCron, SeedIds.Users.Joel, true, true, true));
    }

    [Test]
    public async Task Create_WhenSaved_ShouldTakeTheDueTimeAndTheStampsFromTheDatabaseClock()
    {
        var project = await ArrangeAsync();
        DateTimeOffset? seenNow = null;
        _schedules.OnPreview = (_, now, _) =>
        {
            seenNow = now;
            return new RitualSchedulePreview(null, DefaultCron, "Weekdays at 02:00", [now.AddHours(2)]);
        };
        var before = await DatabaseNowAsync();

        var id = await CreateAsync(project.ProjectId, Body());

        var after = await DatabaseNowAsync();
        var stored = await StoredAsync(id);
        (seenNow >= before && seenNow <= after, stored.NextDueAt, stored.SavedAt >= before && stored.SavedAt <= after).ShouldBe((true, seenNow!.Value.AddHours(2), true));
    }

    [Test]
    public async Task Create_WhenOff_ShouldHaveNoDueTime()
    {
        var project = await ArrangeAsync();

        var id = await CreateAsync(project.ProjectId, Body(enabled: false));

        (await StoredAsync(id)).ShouldSatisfyAllConditions(s => s.Enabled.ShouldBeFalse(), s => s.NextDueAt.ShouldBeNull());
    }

    [TestCase("name", 1, true)]
    [TestCase("name", 200, true)]
    [TestCase("name", 0, false)]
    [TestCase("name", 201, false)]
    [TestCase("prompt", 1, true)]
    [TestCase("prompt", 20_000, true)]
    [TestCase("prompt", 0, false)]
    [TestCase("prompt", 20_001, false)]
    public async Task Create_WhenAFieldIsAtItsLimit_ShouldAcceptInsideAndNameTheFieldOutside(string field, int length, bool accepted)
    {
        var project = await ArrangeAsync();
        var body = Body();
        body[field] = new string('x', length);

        using var response = await Api.PostJsonAsync(Url(project.ProjectId), body);

        if (accepted)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return;
        }

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, field));
    }

    [Test]
    public async Task Create_WhenTheNameIsOnlySpaces_ShouldBeAValidationErrorOnName()
    {
        var project = await ArrangeAsync();

        var error = await ErrorAsync(await Api.PostJsonAsync(Url(project.ProjectId), Body("   ")), HttpStatusCode.BadRequest);

        error.Field.ShouldBe("name");
    }

    [Test]
    public async Task Create_WhenTheScheduleHasAnError_ShouldBeAValidationErrorOnScheduleAndStoreNothing()
    {
        var project = await ArrangeAsync();
        _schedules.OnPreview = (_, _, _) => new RitualSchedulePreview("It would run more than once an hour.", null, null, []);

        var error = await ErrorAsync(await Api.PostJsonAsync(Url(project.ProjectId), Body()), HttpStatusCode.BadRequest);

        await using var connection = await OpenDatabaseAsync();
        var count = await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM ritual WHERE project_id = @id", new { id = project.ProjectId });
        (error.Field, error.Error, count).ShouldBe(("schedule", "It would run more than once an hour.", 0));
    }

    [Test]
    public async Task Create_WhenTheConnectionIsLive_ShouldStoreIt()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var other = await AgentSessionSeeds.InsertConnectionAsync(connection);

        var id = await CreateAsync(project.ProjectId, Body(connectionId: other));

        (await StoredAsync(id)).ConnectionId.ShouldBe(other);
    }

    [Test]
    public async Task Create_WhenTheConnectionIsArchived_ShouldBeAValidationErrorOnConnectionId()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var archived = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @archived", new { archived });

        var error = await ErrorAsync(await Api.PostJsonAsync(Url(project.ProjectId), Body(connectionId: archived)), HttpStatusCode.BadRequest);

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "connectionId"));
    }

    [Test]
    public async Task Create_WhenTheConnectionIsNotAvailableToTheProject_ShouldBeAValidationErrorOnConnectionId()
    {
        var project = await ArrangeAsync();

        var error = await ErrorAsync(await Api.PostJsonAsync(Url(project.ProjectId), Body(connectionId: Guid.NewGuid())), HttpStatusCode.BadRequest);

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "connectionId"));
    }

    [Test]
    public async Task Update_WhenTheConnectionIsArchived_ShouldBeAValidationErrorOnConnectionId()
    {
        var project = await ArrangeAsync();
        var ritual = await SeedAsync(project.ProjectId);
        await using var connection = await OpenDatabaseAsync();
        var archived = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @archived", new { archived });

        var error = await ErrorAsync(await Api.PutJsonAsync(Url(project.ProjectId, $"/{ritual}"), Body(connectionId: archived)), HttpStatusCode.BadRequest);

        error.Field.ShouldBe("connectionId");
    }

    [Test]
    public async Task Form_WhenTheRitualsOwnConnectionWasArchived_ShouldSendNoConnectionAndNotOfferIt()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var own = await AgentSessionSeeds.InsertConnectionAsync(connection);
        var ritual = await SeedAsync(project.ProjectId, s => s.WithConnection(own));
        await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @own", new { own });

        using var response = await Api.GetAsync(Url(project.ProjectId, $"/form?ritualId={ritual}"));

        var form = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var offered = form["connections"]!.AsArray().Select(c => c!["id"]!.GetValue<string>()).ToList();
        (form["ritual"]!["connectionId"], offered.Contains(own.ToString()), offered.Contains(project.ConnectionId.ToString())).ShouldBe((null, false, true));
    }

    [Test]
    public async Task Form_WhenTheRitualUsesALiveConnection_ShouldSendItsId()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var own = await AgentSessionSeeds.InsertConnectionAsync(connection);
        var ritual = await SeedAsync(project.ProjectId, s => s.WithConnection(own));

        using var response = await Api.GetAsync(Url(project.ProjectId, $"/form?ritualId={ritual}"));

        JsonNode.Parse(await response.Content.ReadAsStringAsync())!["ritual"]!["connectionId"]!.GetValue<string>().ShouldBe(own.ToString());
    }

    [Test]
    public async Task Form_WhenNew_ShouldHaveNoRitualTheProjectsConnectionAndTheViewersZone()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var name = await connection.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @id", new { id = project.ConnectionId });

        using var response = await Api.GetAsync(Url(project.ProjectId, "/form"));

        var form = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        (form["ritual"], form["defaultConnectionName"]!.GetValue<string>(), form["zoneLabel"]!.GetValue<string>().Length > 0).ShouldBe((null, name, true));
    }

    [Test]
    public async Task Update_WhenAnotherAdminEdits_ShouldMakeTheRitualRunAsThemAndTheirSwitchShouldNot()
    {
        var project = await ArrangeAsync();
        var id = await CreateAsync(project.ProjectId, Body());
        var priya = Api.ActingAs(TestUser.Priya);

        var original = await StoredAsync(id);

        using var switched = await priya.PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = false });
        var afterSwitch = await StoredAsync(id);
        using var edited = await priya.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body("Renamed"));
        var afterEdit = await StoredAsync(id);

        (switched.StatusCode, afterSwitch.SavedBy, afterSwitch.SavedAt, edited.StatusCode, afterEdit.SavedBy, afterEdit.Name)
            .ShouldBe((HttpStatusCode.NoContent, SeedIds.Users.Joel, original.SavedAt, HttpStatusCode.NoContent, SeedIds.Users.Priya, "Renamed"));
    }

    [Test]
    public async Task SetEnabled_WhenSwitchedOn_ShouldNotChangeSavedByOrSavedAt()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithEnabled(false));
        var before = await StoredAsync(id);

        using var response = await Api.ActingAs(TestUser.Priya).PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = true });

        var after = await StoredAsync(id);
        (response.StatusCode, after.SavedBy, after.SavedAt, after.Enabled).ShouldBe((HttpStatusCode.NoContent, before.SavedBy, before.SavedAt, true));
    }

    [Test]
    public async Task SetEnabled_WhenSwitchedOnAfterALongTimeOff_ShouldSetTheFirstTimeAfterNow()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithEnabled(false));
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE ritual SET saved_at = now() - interval '45 days' WHERE id = @id", new { id });
        }

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = true });

        var stored = await StoredAsync(id);
        var call = _schedules.Calls.Last(c => c.Method == "Preview");
        var now = (DateTimeOffset)call.Arguments[1]!;
        var dbNow = await DatabaseNowAsync();
        (response.StatusCode, stored.NextDueAt > dbNow, stored.NextDueAt).ShouldBe((HttpStatusCode.NoContent, true, now.AddHours(1)));
    }

    [Test]
    public async Task SetEnabled_WhenSwitchedOff_ShouldClearTheDueTimeAndLeaveALiveRunAlone()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId);
        await using var connection = await OpenDatabaseAsync();
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(connection, id, project.ConnectionId, "working");

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = false });

        var state = await connection.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @sessionId", new { sessionId });
        var stored = await StoredAsync(id);
        (response.StatusCode, stored.Enabled, stored.NextDueAt, state).ShouldBe((HttpStatusCode.NoContent, false, null, "working"));
    }

    [Test]
    public async Task SetEnabled_WhenAlreadyInThatState_ShouldDoNothing()
    {
        var project = await ArrangeAsync();
        var due = await LaterAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithNextDueAt(due));
        var before = await StoredAsync(id);
        var previewsBefore = _schedules.Calls.Count(c => c.Method == "Preview");

        using var response = await Api.ActingAs(TestUser.Priya).PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = true });

        var after = await StoredAsync(id);
        (response.StatusCode, after.NextDueAt, after.SavedBy, _schedules.Calls.Count(c => c.Method == "Preview") - previewsBefore).ShouldBe((HttpStatusCode.NoContent, due, before.SavedBy, 0));
    }

    [Test]
    public async Task Update_WhenOnlyThePromptChanges_ShouldKeepTheDueTime()
    {
        var project = await ArrangeAsync();
        var due = await LaterAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithNextDueAt(due));

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(prompt: "A new prompt."));

        var stored = await StoredAsync(id);
        (response.StatusCode, stored.NextDueAt, stored.Prompt).ShouldBe((HttpStatusCode.NoContent, due, "A new prompt."));
    }

    [Test]
    public async Task Update_WhenTheCronChangesOnARitualThatIsOn_ShouldWorkTheDueTimeOutAgain()
    {
        var project = await ArrangeAsync();
        var due = await LaterAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithNextDueAt(due));
        _schedules.OnPreview = (_, now, _) => new RitualSchedulePreview(null, OtherCron, "Mondays at 05:30", [now.AddHours(3)]);

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body());

        var stored = await StoredAsync(id);
        var now = (DateTimeOffset)_schedules.Calls.Last(c => c.Method == "Preview").Arguments[1]!;
        (response.StatusCode, stored.Cron, stored.NextDueAt).ShouldBe((HttpStatusCode.NoContent, OtherCron, now.AddHours(3)));
    }

    [Test]
    public async Task Update_WhenItSwitchesAnOffRitualOn_ShouldFollowTheSwitchAndStillChangeSavedBy()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithEnabled(false));

        using var response = await Api.ActingAs(TestUser.Priya).PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(enabled: true));

        var stored = await StoredAsync(id);
        (response.StatusCode, stored.Enabled, stored.NextDueAt is not null, stored.SavedBy).ShouldBe((HttpStatusCode.NoContent, true, true, SeedIds.Users.Priya));
    }

    [Test]
    public async Task Update_WhenItSwitchesAnOnRitualOff_ShouldClearTheDueTime()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId);

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(enabled: false));

        var stored = await StoredAsync(id);
        (response.StatusCode, stored.Enabled, stored.NextDueAt).ShouldBe((HttpStatusCode.NoContent, false, null));
    }

    [Test]
    public async Task Update_WhenAnOffRitualStaysOff_ShouldKeepNoDueTime()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithEnabled(false));
        _schedules.OnPreview = (_, now, _) => new RitualSchedulePreview(null, OtherCron, "Mondays at 05:30", [now.AddHours(3)]);

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(enabled: false));

        var stored = await StoredAsync(id);
        (response.StatusCode, stored.Cron, stored.NextDueAt).ShouldBe((HttpStatusCode.NoContent, OtherCron, null));
    }

    [Test]
    public async Task SetEnabled_WhenTheCronIsCustom_ShouldReadTheStoredCronAndPreviewItInUtc()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId, s => s.WithEnabled(false).WithCron(OtherCron));

        using var response = await Api.PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = true });

        var read = _schedules.Calls.Last(c => c.Method == "Read");
        var preview = _schedules.Calls.Last(c => c.Method == "Preview");
        (response.StatusCode, read.Arguments[0], ((TimeZoneInfo)preview.Arguments[2]!).BaseUtcOffset).ShouldBe((HttpStatusCode.NoContent, OtherCron, TimeSpan.Zero));
    }

    [Test]
    public async Task Preview_WhenTheScheduleIsGood_ShouldAnswerLabelsInTheViewersZoneAndInUtc()
    {
        var project = await ArrangeAsync();
        var body = new JsonObject { ["schedule"] = Body()["schedule"]!.DeepClone() };

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, "/schedule-preview"), body);

        var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var first = answer["nextRuns"]![0]!;
        (response.StatusCode, answer["error"], answer["cron"]!.GetValue<string>(), answer["text"]!.GetValue<string>(), answer["nextRuns"]!.AsArray().Count, first["label"]!.GetValue<string>().Length > 0, first["utcLabel"]!.GetValue<string>().EndsWith("UTC", StringComparison.Ordinal))
            .ShouldBe((HttpStatusCode.OK, null, DefaultCron, "Weekdays at 02:00", 2, true, true));
    }

    [Test]
    public async Task Preview_WhenTheScheduleIsBad_ShouldBeOkWithTheErrorSet()
    {
        var project = await ArrangeAsync();
        _schedules.OnPreview = (_, _, _) => new RitualSchedulePreview("Choose at least one day.", null, null, []);
        var body = new JsonObject { ["schedule"] = Body()["schedule"]!.DeepClone() };

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, "/schedule-preview"), body);

        var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        (response.StatusCode, answer["error"]!.GetValue<string>(), answer["cron"], answer["text"], answer["nextRuns"]!.AsArray().Count).ShouldBe((HttpStatusCode.OK, "Choose at least one day.", null, null, 0));
    }

    private sealed record AdminRoute(string Name, string Method, string Path, JsonObject? Content);

    private static IEnumerable<AdminRoute> AdminRoutes(Guid ritual) =>
    [
        new("form", "GET", $"/form?ritualId={ritual}", null),
        new("preview", "POST", "/schedule-preview", new JsonObject { ["schedule"] = Body()["schedule"]!.DeepClone() }),
        new("create", "POST", string.Empty, Body()),
        new("update", "PUT", $"/{ritual}", Body()),
        new("enabled", "PUT", $"/{ritual}/enabled", new JsonObject { ["enabled"] = false }),
    ];

    public static IEnumerable<TestCaseData> RouteNames() => AdminRoutes(Guid.Empty).Select(r => new TestCaseData(r.Name).SetArgDisplayNames(r.Name));

    private static Task<HttpResponseMessage> SendAsync(ApiClient api, AdminRoute route, Guid projectId)
    {
        var url = Url(projectId, route.Path);
        return route.Method switch
        {
            "GET" => api.GetAsync(url),
            "POST" => api.PostJsonAsync(url, route.Content),
            _ => api.PutJsonAsync(url, route.Content),
        };
    }

    [TestCaseSource(nameof(RouteNames))]
    public async Task Route_WhenAMemberCalls_ShouldBeForbidden(string name)
    {
        var project = await ArrangeAsync();
        var ritual = await SeedAsync(project.ProjectId);
        var route = AdminRoutes(ritual).Single(r => r.Name == name);

        var error = await ErrorAsync(await SendAsync(Api.ActingAs(TestUser.Mei), route, project.ProjectId), HttpStatusCode.Forbidden);

        error.Code.ShouldBe(ApiErrorCodes.Forbidden);
    }

    [TestCaseSource(nameof(RouteNames))]
    public async Task Route_WhenOutsideTheProject_ShouldBeNotFound(string name)
    {
        var project = await ArrangeAsync();
        var ritual = await SeedAsync(project.ProjectId);
        var route = AdminRoutes(ritual).Single(r => r.Name == name);

        var error = await ErrorAsync(await SendAsync(Api.ActingAs(TestUser.Kai), route, project.ProjectId), HttpStatusCode.NotFound);

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCaseSource(nameof(RouteNames))]
    public async Task Route_WhenRitualsAreOff_ShouldAnswerRitualsDisabled(string name)
    {
        var project = await ArrangeAsync(ritualsOn: false);
        var route = AdminRoutes(Guid.NewGuid()).Single(r => r.Name == name);

        var error = await ErrorAsync(await SendAsync(Api, route, project.ProjectId), HttpStatusCode.Forbidden);

        error.Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
    }

    [Test]
    public async Task Route_WhenRitualsAreOffAndTheBodyIsBad_ShouldAnswerRitualsDisabledBeforeValidating()
    {
        var project = await ArrangeAsync(ritualsOn: false);

        var error = await ErrorAsync(await Api.PostJsonAsync(Url(project.ProjectId), Body(name: string.Empty)), HttpStatusCode.Forbidden);

        error.Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
    }

    [TestCase("form")]
    [TestCase("update")]
    [TestCase("enabled")]
    public async Task Route_WhenTheRitualIsUnknown_ShouldBeNotFound(string name)
    {
        var project = await ArrangeAsync();
        var route = AdminRoutes(Guid.NewGuid()).Single(r => r.Name == name);

        var error = await ErrorAsync(await SendAsync(Api, route, project.ProjectId), HttpStatusCode.NotFound);

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCase("form")]
    [TestCase("update")]
    [TestCase("enabled")]
    public async Task Route_WhenTheRitualBelongsToAnotherProject_ShouldBeNotFound(string name)
    {
        var project = await ArrangeAsync();
        var other = await ArrangeAsync();
        var foreign = await SeedAsync(other.ProjectId);
        var route = AdminRoutes(foreign).Single(r => r.Name == name);

        var error = await ErrorAsync(await SendAsync(Api, route, project.ProjectId), HttpStatusCode.NotFound);

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Update_WhenTheBodyIsBadAndTheRitualIsUnknown_ShouldBeAValidationErrorBecauseTheBodyIsCheckedFirst()
    {
        var project = await ArrangeAsync();

        var error = await ErrorAsync(await Api.PutJsonAsync(Url(project.ProjectId, $"/{Guid.NewGuid()}"), Body(name: string.Empty)), HttpStatusCode.BadRequest);

        error.Field.ShouldBe("name");
    }

    [Test]
    public async Task Update_WhenTheBodyIsRefused_ShouldChangeNothing()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId);
        var before = await StoredAsync(id);

        using var response = await Api.ActingAs(TestUser.Priya).PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(prompt: string.Empty));

        (response.StatusCode, await StoredAsync(id)).ShouldBe((HttpStatusCode.BadRequest, before));
    }

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(20);

    // Polls the server (each poll is a round trip, no sleep) until a backend of this database waits on a lock in a statement about a ritual,
    // or the request ends, or the time is up.
    private async Task WaitUntilBlockedOrFinishedAsync(Task request)
    {
        using var timeout = new CancellationTokenSource(LockTimeout);
        await using var connection = await OpenDatabaseAsync();
        while (!request.IsCompleted && !timeout.IsCancellationRequested)
        {
            var waiting = await connection.QuerySingleAsync<int>(
                "SELECT count(*)::int FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE '%ritual%'");
            if (waiting > 0)
            {
                return;
            }

            await Task.Yield();
        }
    }

    private List<RitualChanged> Changes(Guid projectId, out IDisposable subscription)
    {
        var seen = new List<RitualChanged>();
        subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(projectId, e =>
        {
            if (e is RitualChanged changed)
            {
                lock (seen)
                {
                    seen.Add(changed);
                }
            }

            return Task.CompletedTask;
        });
        return seen;
    }

    [Test]
    public async Task Update_WhenTheSchedulerHoldsTheRow_ShouldWaitAndKeepTheDueTimeTheSchedulerWrote()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId);
        var later = await LaterAsync();
        var committed = false;
        await using var scheduler = await OpenDatabaseAsync();
        await using var transaction = await scheduler.BeginTransactionAsync();
        try
        {
            await scheduler.ExecuteAsync("SELECT 1 FROM ritual WHERE id = @id FOR UPDATE", new { id }, transaction);
            await scheduler.ExecuteAsync("UPDATE ritual SET next_due_at = @later WHERE id = @id", new { id, later }, transaction);

            var put = Api.PutJsonAsync(Url(project.ProjectId, $"/{id}"), Body(prompt: "A new prompt."));
            await WaitUntilBlockedOrFinishedAsync(put);

            put.IsCompleted.ShouldBeFalse("the edit must wait for the scheduler's row lock");
            await transaction.CommitAsync();
            committed = true;
            using var response = await put;

            var stored = await StoredAsync(id);
            (response.StatusCode, stored.NextDueAt, stored.Prompt).ShouldBe((HttpStatusCode.NoContent, later, "A new prompt."));
        }
        finally
        {
            if (!committed)
            {
                await transaction.RollbackAsync();
            }
        }
    }

    [Test]
    public async Task SetEnabled_WhenTheSchedulerSwitchedItOffWhileWaiting_ShouldChangeNothingAndPublishNothing()
    {
        var project = await ArrangeAsync();
        var id = await SeedAsync(project.ProjectId);
        var changes = Changes(project.ProjectId, out var subscription);
        var committed = false;
        await using var scheduler = await OpenDatabaseAsync();
        await using var transaction = await scheduler.BeginTransactionAsync();
        try
        {
            await scheduler.ExecuteAsync("SELECT 1 FROM ritual WHERE id = @id FOR UPDATE", new { id }, transaction);
            await scheduler.ExecuteAsync("UPDATE ritual SET enabled = false, next_due_at = NULL WHERE id = @id", new { id }, transaction);

            var put = Api.PutJsonAsync(Url(project.ProjectId, $"/{id}/enabled"), new JsonObject { ["enabled"] = false });
            await WaitUntilBlockedOrFinishedAsync(put);

            put.IsCompleted.ShouldBeFalse("the switch must wait for the scheduler's row lock");
            await transaction.CommitAsync();
            committed = true;
            using var response = await put;

            var stored = await StoredAsync(id);
            int published;
            lock (changes)
            {
                published = changes.Count;
            }

            (response.StatusCode, stored.Enabled, stored.NextDueAt, published).ShouldBe((HttpStatusCode.NoContent, false, null, 0));
        }
        finally
        {
            subscription.Dispose();
            if (!committed)
            {
                await transaction.RollbackAsync();
            }
        }
    }
}
