using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Meetings.KeyGate;

// The Meetings switch on a project's General settings: read, saved by an admin, kept when a body leaves it out, refused for a member. Joel is the admin, Priya a member.
[TestFixture]
public class MeetingsSettingApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private Task<HttpResponseMessage> PutAsync(ArrangedProject project, ProjectSettingsDto loaded, bool? meetingsEnabled, ApiClient? api = null)
        => (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays) { MeetingsEnabled = meetingsEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));

    [Test]
    public async Task Update_WhenAdminTurnsMeetingsOnAndOff_ShouldReadItBack()
    {
        var project = await ArrangeAsync();
        var loaded = await LoadAsync(project);
        loaded.General.MeetingsEnabled.ShouldBeFalse();

        using var on = await PutAsync(project, loaded, true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.MeetingsEnabled.ShouldBeTrue();

        using var off = await PutAsync(project, loaded, false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.MeetingsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task Update_WhenSwitchLeftOut_ShouldKeepTheSavedOne()
    {
        var project = await ArrangeAsync();
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var response = await PutAsync(project, await LoadAsync(project), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.MeetingsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task Update_WhenNotProjectAdmin_ShouldBeRefusedAndLeaveTheSwitch()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, await LoadAsync(project), true, Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).General.MeetingsEnabled.ShouldBeFalse();
    }
}
