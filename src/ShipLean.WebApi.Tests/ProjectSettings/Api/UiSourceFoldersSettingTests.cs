using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// The UI source folders on a project's General settings (SHIP-3175): saved by an admin, kept when a body leaves them out, cleared by
// an empty list, refused for a member. Joel is the admin, Priya a member.
[TestFixture]
public class UiSourceFoldersSettingTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<ProjectSettingsDto> LoadAsync(ArrangedProject project)
        => await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private async Task<HttpResponseMessage> PutAsync(ArrangedProject project, IReadOnlyList<string>? folders, ApiClient? api = null)
    {
        var loaded = await LoadAsync(project);
        return await (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays) { UiSourceFolders = folders },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));
    }

    private async Task SaveAsync(ArrangedProject project, IReadOnlyList<string>? folders)
    {
        using var response = await PutAsync(project, folders);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private IEnumerable<object> TrackedCounts(ArrangedProject project)
        => Recorder.Events.Where(e => e.Name == UsageEventNames.UiSourceFoldersSettingChanged && e.ProjectId == project.Id).Select(e => e.Properties[UsageProps.Count]);

    [Test]
    public async Task UiSourceFolders_WhenAdminSavesThem_ShouldReadBackAsPathsFromTheRoot()
    {
        var project = await ArrangeAsync();
        (await LoadAsync(project)).General.UiSourceFolders.ShouldBeEmpty();

        await SaveAsync(project, [" ./web/src/ ", "", "/mobile/src", "web/src"]);

        (await LoadAsync(project)).General.UiSourceFolders.ShouldBe(["web/src", "mobile/src"]);
    }

    [Test]
    public async Task UiSourceFolders_WhenLeftOutOrEmptied_ShouldBeKeptThenCleared()
    {
        var project = await ArrangeAsync();
        await SaveAsync(project, ["web/src"]);

        await SaveAsync(project, null);
        (await LoadAsync(project)).General.UiSourceFolders.ShouldBe(["web/src"]);
        await SaveAsync(project, []);

        (await LoadAsync(project)).General.UiSourceFolders.ShouldBeEmpty();
        TrackedCounts(project).ShouldBe([1, 0]);
    }

    [TestCase("web/../src")]
    [TestCase("web//src")]
    [TestCase(".")]
    [TestCase("/")]
    [TestCase("web/*")]
    [TestCase("web\\src")]
    [TestCase("C:/web")]
    public async Task UiSourceFolders_WhenNotAPathFromTheRoot_ShouldBeRefusedAndSaveNothing(string folder)
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, ["web/src", folder]);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        (await LoadAsync(project)).General.UiSourceFolders.ShouldBeEmpty();
    }

    [Test]
    public async Task UiSourceFolders_WhenMoreThanTwenty_ShouldBeRefused()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, [.. Enumerable.Range(1, 21).Select(i => $"app{i}/src")]);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task UiSourceFolders_WhenAMemberSaves_ShouldBeForbidden()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, ["web/src"], Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).General.UiSourceFolders.ShouldBeEmpty();
    }
}
