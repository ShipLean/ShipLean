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

namespace ShipLean.WebApi.Tests.Design;

// The Design switch on a project's General settings: read, saved by an admin, kept when a body leaves it out, refused for a member. Joel is the admin, Priya a member.
[TestFixture]
public class DesignSettingApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private Task<HttpResponseMessage> PutAsync(ArrangedProject project, ProjectSettingsDto loaded, bool? designEnabled, ApiClient? api = null, bool? designReviewEnabled = null)
        => (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays) { DesignEnabled = designEnabled, DesignReviewEnabled = designReviewEnabled },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));

    [Test]
    public async Task DesignSetting_WhenAdminTurnsItOn_ShouldShowInSettingsAndProjectList()
    {
        var project = await ArrangeAsync();
        var loaded = await LoadAsync(project);
        loaded.General.DesignEnabled.ShouldBeFalse();

        using var on = await PutAsync(project, loaded, true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.DesignEnabled.ShouldBeTrue();
        (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id).DesignEnabled.ShouldBeTrue();

        using var off = await PutAsync(project, loaded, false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.DesignEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task Settings_WhenDesignReviewTurnedOn_ShouldShowInTheShellSummary()
    {
        var project = await ArrangeAsync();

        using var on = await PutAsync(project, await LoadAsync(project), true, designReviewEnabled: true);

        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.DesignReviewEnabled.ShouldBeTrue();
        (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id).DesignReviewEnabled.ShouldBeTrue();
        Recorder.Events.Count(e => e.Name == UsageEventNames.DesignReviewSettingChanged && e.ProjectId == project.Id).ShouldBe(1);
    }

    [Test]
    public async Task Settings_WhenDesignTurnedOffWithReviewOn_ShouldKeepReviewSavedAndNotTrack()
    {
        var project = await ArrangeAsync();
        using var on = await PutAsync(project, await LoadAsync(project), true, designReviewEnabled: true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        int ReviewChanges() => Recorder.Events.Count(e => e.Name == UsageEventNames.DesignReviewSettingChanged && e.ProjectId == project.Id);
        ReviewChanges().ShouldBe(1);

        using var off = await PutAsync(project, await LoadAsync(project), false, designReviewEnabled: true);

        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());
        var general = (await LoadAsync(project)).General;
        (general.DesignEnabled, general.DesignReviewEnabled).ShouldBe((false, true));
        ReviewChanges().ShouldBe(1);
    }

    [Test]
    public async Task Settings_WhenDesignTurnedOffWithReviewOn_ShouldShowReviewOffInTheShellSummary()
    {
        var project = await ArrangeAsync();
        using var on = await PutAsync(project, await LoadAsync(project), true, designReviewEnabled: true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        using var off = await PutAsync(project, await LoadAsync(project), false, designReviewEnabled: true);
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());

        var summary = (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id);

        (summary.DesignEnabled, summary.DesignReviewEnabled).ShouldBe((false, false));
        (await LoadAsync(project)).General.DesignReviewEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task Settings_WhenDesignOff_ShouldRefuseTurningDesignReviewOn()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, await LoadAsync(project), false, designReviewEnabled: true);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "designReviewEnabled"));
        (await LoadAsync(project)).General.DesignReviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task DesignSetting_WhenPutOmitsIt_ShouldKeepTheSavedValue()
    {
        var project = await ArrangeAsync();
        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var response = await PutAsync(project, await LoadAsync(project), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LoadAsync(project)).General.DesignEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task DesignSetting_WhenMemberPuts_ShouldBeRefused()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, await LoadAsync(project), true, Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).General.DesignEnabled.ShouldBeFalse();
    }

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private int Changes(ArrangedProject project)
        => Recorder.Events.Count(e => e.Name == UsageEventNames.DesignSettingChanged && e.ProjectId == project.Id);

    [Test]
    public async Task DesignSetting_WhenChangedUnchangedOrOmitted_ShouldTrackOnlyTheChanges()
    {
        var project = await ArrangeAsync();

        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);
        Changes(project).ShouldBe(1);

        using var same = await PutAsync(project, await LoadAsync(project), true);
        same.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var omitted = await PutAsync(project, await LoadAsync(project), null);
        omitted.StatusCode.ShouldBe(HttpStatusCode.OK);
        Changes(project).ShouldBe(1);

        using var off = await PutAsync(project, await LoadAsync(project), false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);
        Changes(project).ShouldBe(2);
    }

    [Test]
    public async Task DesignSetting_WhenTurnedOnAndOff_ShouldTrackEnabledTrueThenFalse()
    {
        var project = await ArrangeAsync();

        using var on = await PutAsync(project, await LoadAsync(project), true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var off = await PutAsync(project, await LoadAsync(project), false);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);

        Recorder.Events.Where(e => e.Name == UsageEventNames.DesignSettingChanged && e.ProjectId == project.Id)
            .Select(e => e.Properties[UsageProps.Enabled]).ShouldBe([true, false]);
    }
}
