using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// Turning sprints off is refused while a sprint still has to be closed (SHIP-810 D6, D8, D9). Sprint dates are days from today.
[TestFixture]
public class TurnSprintsOffApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    [Test]
    public async Task SaveGeneral_WhenASprintIsUnclosed_ShouldRefuseTurningSprintsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        await SprintAsync(connection, project, "Sprint 2", -3, 0);
        var loaded = await LoadAsync(project);

        using var response = await PutAsync(project, loaded, false, "Renamed");

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict);
        error.Error.ShouldBe("Sprint 2 is still running. Close it, then turn sprints off.");
        error.Field.ShouldBe("sprintsEnabled");
        var after = await LoadAsync(project);
        after.General.SprintsEnabled.ShouldBeTrue();
        after.General.Name.ShouldBe(loaded.General.Name);
    }

    [Test]
    public async Task SaveGeneral_WhenAnEndedSprintHoldsUnfinishedWork_ShouldRefuseNamingTheOldest()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        await SprintAsync(connection, project, "Sprint 2", -3, 3);
        var ended = await SprintAsync(connection, project, "Sprint 1", -20, -7);
        await StoryAsync(connection, project, ended, "Active");

        using var response = await PutAsync(project, await LoadAsync(project), false);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Error
            .ShouldBe("Sprint 1 still has unfinished work. Close it, then turn sprints off.");
        var toClose = await ToCloseAsync(project);
        toClose.Select(s => (s.Name, s.Status)).ShouldBe([("Sprint 1", SprintStatus.Past), ("Sprint 2", SprintStatus.Current)]);
    }

    [Test]
    public async Task CheckSettings_WhenASprintIsUnclosed_ShouldRefuseTurningSprintsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        await SprintAsync(connection, project, "Sprint 2", -3, 3);
        await using var scope = Host.Services.CreateAsyncScope();
        var settings = scope.ServiceProvider.GetRequiredService<IProjectSettings>();
        var current = await settings.GetAsync(project.Id);
        var general = new ProjectGeneralPut(
            current.General.Name, current.General.Description, current.General.WorkingDays, null, null, null, null, SprintsEnabled: false);

        var refused = await Should.ThrowAsync<ApiException>(() => settings.CheckAsync(
            project.Id, new ProjectSettingsChange(general, current.Sprints, new StateChanges([], [], [], []))));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task SaveGeneral_WhenOnlyFutureSprintsExist_ShouldTurnSprintsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        var future = await SprintAsync(connection, project, "Sprint 3", 1, 14);
        await StoryAsync(connection, project, future, "New");

        using var response = await PutAsync(project, await LoadAsync(project), false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.SprintsEnabled.ShouldBeFalse();
        (await connection.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM sprint WHERE id = @future AND archived_at IS NULL AND rollover_status IS NULL", new { future })).ShouldBe(1);
    }

    [Test]
    public async Task SaveGeneral_WhenSprintsAlreadyOff_ShouldSaveAgain()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        await SprintAsync(connection, project, "Sprint 2", -3, 3);
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @Id", new { project.Id });

        using var response = await PutAsync(project, await LoadAsync(project), false, "Renamed");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.Name.ShouldBe("Renamed");
    }

    [Test]
    public async Task SaveGeneral_WhenTheRunningSprintWasClosedToday_ShouldTurnSprintsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        var closed = await SprintAsync(connection, project, "Sprint 2", -3, 0);
        await StoryAsync(connection, project, closed, "Active");
        await connection.ExecuteAsync("UPDATE sprint SET rollover_status = 'decided' WHERE id = @closed", new { closed });

        using var response = await PutAsync(project, await LoadAsync(project), false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await ToCloseAsync(project)).ShouldBeEmpty();
    }

    [Test]
    public async Task SaveGeneral_WhenAnOldSprintHasNothingUnfinished_ShouldTurnSprintsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        var old = await SprintAsync(connection, project, "Sprint 1", -20, -7);
        await StoryAsync(connection, project, old, "Closed");
        await StoryAsync(connection, project, old, "Removed");
        var deleted = await SprintAsync(connection, project, "Deleted", -3, 3);
        await connection.ExecuteAsync("UPDATE sprint SET archived_at = now() WHERE id = @deleted", new { deleted });

        using var response = await PutAsync(project, await LoadAsync(project), false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.SprintsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task SaveGeneral_WhenSprintsTurnedOffAndOnAgain_ShouldKeepSprintsAndForecast()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangeAsync(connection);
        var future = await SprintAsync(connection, project, "Sprint 3", 1, 10);
        var arranged = await LoadAsync(project);
        using var configured = await PutAsync(project, arranged with { Sprints = new ProjectForecastSettings(5, 21.5m, SprintNaming.YearQuarterNumber) }, true);
        configured.StatusCode.ShouldBe(HttpStatusCode.OK, await configured.Content.ReadAsStringAsync());
        using var capacity = await Api.PutJsonAsync(
            $"api/sprints/{future}/capacity", new SprintCapacityPut([new MemberCapacityPut(SeedIds.Users.Joel, 3.5m, "Away Friday")], 30));
        capacity.StatusCode.ShouldBe(HttpStatusCode.OK, await capacity.Content.ReadAsStringAsync());
        var before = await ForecastAsync(project, future);

        using var off = await PutAsync(project, await LoadAsync(project), false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.SprintsEnabled.ShouldBeFalse();
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());

        (await ForecastAsync(project, future)).ShouldBe(before);
    }

    // The saved settings, the next sprint's name and dates (naming and length), and a sprint's dates and capacity.
    private async Task<(ProjectForecastSettings Settings, SprintCreate Next, string Capacity)> ForecastAsync(ArrangedProject project, Guid sprintId)
        => ((await LoadAsync(project)).Sprints,
            await Api.GetAsync<SprintCreate>($"api/projects/{project.Id}/sprints/next"),
            (await Api.GetAsync<JsonElement>($"api/sprints/{sprintId}/capacity")).GetRawText());

    private static Task<ArrangedProject> ArrangeAsync(NpgsqlConnection connection)
        => ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));

    private static async Task<Guid> SprintAsync(NpgsqlConnection connection, ArrangedProject project, string name, int startsIn, int endsIn)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @projectId, @name, current_date + @startsIn, current_date + @endsIn)",
            new { id, projectId = project.Id, name, startsIn, endsIn });
        return id;
    }

    private async Task StoryAsync(NpgsqlConnection connection, ArrangedProject project, Guid sprintId, string state)
    {
        using var created = await Api.PostJsonAsync("api/work-items", new { projectId = project.Id, type = "story", title = state });
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        await connection.ExecuteAsync(
            "UPDATE work_item SET sprint_id = @sprintId, state_id = @stateId WHERE id = @id",
            new { id, sprintId, stateId = project.State(WorkItemTypeId.Story, state) });
    }

    private Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private Task<List<SprintToCloseDto>> ToCloseAsync(ArrangedProject project)
        => Api.GetAsync<List<SprintToCloseDto>>($"api/projects/{project.Id}/settings/sprints-to-close");

    private Task<HttpResponseMessage> PutAsync(ArrangedProject project, ProjectSettingsDto loaded, bool sprintsEnabled, string? name = null)
        => Api.PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, name ?? loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays) { SprintsEnabled = sprintsEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));
}
