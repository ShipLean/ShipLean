using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Rituals;

// rituals.setting_changed: one event, with enabled, each time an admin's save changes the Rituals switch; none for a save that keeps it or leaves it out.
[TestFixture]
public class RitualsSettingUsageTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        var relay = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE project SET agent_connection_id = @relay WHERE id = @id", new { relay, id = project.Id });
        return project;
    }

    private async Task PutAsync(ArrangedProject project, bool? ritualsEnabled)
    {
        var loaded = await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");
        using var response = await Api.PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays, loaded.General.AgentConnectionId, loaded.General.RepoUrl, loaded.General.RepoBaseBranch) { RitualsEnabled = ritualsEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private IEnumerable<UsageEvent> Changes(ArrangedProject project) => Recorder.Events.Where(e => e.Name == UsageEventNames.RitualsSettingChanged && e.ProjectId == project.Id);

    [Test]
    public async Task RitualsSetting_WhenChangedUnchangedOrOmitted_ShouldTrackOnlyTheChanges()
    {
        var project = await ArrangeAsync();

        await PutAsync(project, true);
        Changes(project).Count().ShouldBe(1);
        await PutAsync(project, true);
        await PutAsync(project, null);
        Changes(project).Count().ShouldBe(1);
        await PutAsync(project, false);

        Changes(project).Select(e => e.Properties[UsageProps.Enabled]).ShouldBe([true, false]);
    }
}
