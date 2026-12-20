using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Rituals;

// The Rituals switch on a project's General settings: saved by an admin who has a live connection, kept when a body leaves it out, refused for a member.
// Joel is the admin, Priya a member.
[TestFixture]
public class ProjectSettingsRitualsTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<ArrangedProject> ArrangeAsync(bool withConnection, bool archived = false)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
        if (withConnection)
        {
            var relay = await AgentSessionSeeds.InsertConnectionAsync(connection);
            await connection.ExecuteAsync("UPDATE project SET agent_connection_id = @relay WHERE id = @id", new { relay, id = project.Id });
            if (archived)
            {
                await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @relay", new { relay });
            }
        }

        return project;
    }

    private async Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private Task<HttpResponseMessage> PutAsync(ArrangedProject project, ProjectSettingsDto loaded, bool? ritualsEnabled, ApiClient? api = null)
        => (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays, loaded.General.AgentConnectionId, loaded.General.RepoUrl, loaded.General.RepoBaseBranch) { RitualsEnabled = ritualsEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));

    [Test]
    public async Task RitualsSetting_WhenAdminTurnsItOn_ShouldShowInSettingsAndProjectList()
    {
        var project = await ArrangeAsync(withConnection: true);
        var loaded = await LoadAsync(project);
        loaded.General.RitualsEnabled.ShouldBeFalse();

        using var response = await PutAsync(project, loaded, true);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeTrue();
        (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id).RitualsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task RitualsSetting_WhenMemberPuts_ShouldBeRefused()
    {
        var project = await ArrangeAsync(withConnection: true);

        using var response = await PutAsync(project, await LoadAsync(project), true, Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task RitualsSetting_WhenTurnedOnWithoutAConnection_ShouldBeRefusedOnTheField()
    {
        var project = await ArrangeAsync(withConnection: false);

        using var response = await PutAsync(project, await LoadAsync(project), true);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "ritualsEnabled"));
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task RitualsSetting_WhenTurnedOnWithAnArchivedConnection_ShouldBeRefusedOnTheField()
    {
        var project = await ArrangeAsync(withConnection: true, archived: true);

        using var response = await PutAsync(project, await LoadAsync(project), true);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "ritualsEnabled"));
    }

    [Test]
    public async Task RitualsSetting_WhenPutOmitsIt_ShouldKeepTheSavedValue()
    {
        var project = await ArrangeAsync(withConnection: true);
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var response = await PutAsync(project, await LoadAsync(project), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task RitualsSetting_WhenAlreadyOnAndTheConnectionHasGone_ShouldStillSaveOtherSettings()
    {
        var project = await ArrangeAsync(withConnection: true);
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET agent_connection_id = NULL WHERE id = @id", new { id = project.Id });
        }

        using var same = await PutAsync(project, await LoadAsync(project), true);
        using var omitted = await PutAsync(project, await LoadAsync(project), null);

        same.StatusCode.ShouldBe(HttpStatusCode.OK, await same.Content.ReadAsStringAsync());
        omitted.StatusCode.ShouldBe(HttpStatusCode.OK, await omitted.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task RitualsSetting_WhenTurnedOff_ShouldSaveWithoutAConnection()
    {
        var project = await ArrangeAsync(withConnection: false);
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectRituals.SetEnabledAsync(connection, project.Id);
        }

        using var response = await PutAsync(project, await LoadAsync(project), false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.RitualsEnabled.ShouldBeFalse();
    }
}
