using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// The sprints switch on a project's General settings: read, saved by an admin, kept when a body leaves it out, refused for a member. Joel is the admin, Priya a member.
[TestFixture]
public class SprintsSettingApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private Task<HttpResponseMessage> PutAsync(ArrangedProject project, ProjectSettingsDto loaded, bool? sprintsEnabled, ApiClient? api = null)
        => (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays) { SprintsEnabled = sprintsEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));

    [Test]
    public async Task SaveGeneral_WhenSprintsEnabledIsNull_ShouldKeepTheSavedValue()
    {
        var project = await ArrangeAsync();
        using var off = await PutAsync(project, await LoadAsync(project), false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());

        using var response = await PutAsync(project, await LoadAsync(project), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.SprintsEnabled.ShouldBeFalse();
        (await SummaryAsync(project)).SprintsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task SaveGeneral_WhenNotProjectAdmin_ShouldBeRefused()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, await LoadAsync(project), false, Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).General.SprintsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task SaveGeneral_WhenSprintsSwitched_ShouldTrackOnlyTheChanges()
    {
        var project = await ArrangeAsync();

        using var same = await PutAsync(project, await LoadAsync(project), true);
        same.StatusCode.ShouldBe(HttpStatusCode.OK, await same.Content.ReadAsStringAsync());
        using var off = await PutAsync(project, await LoadAsync(project), false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var omitted = await PutAsync(project, await LoadAsync(project), null);
        omitted.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);

        Recorder.Events.Where(e => e.Name == UsageEventNames.SprintsSettingChanged && e.ProjectId == project.Id)
            .Select(e => e.Properties[UsageProps.Enabled]).ShouldBe([false, true]);
    }

    private async Task<ProjectSummaryDto> SummaryAsync(ArrangedProject project)
        => (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id);

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
}
