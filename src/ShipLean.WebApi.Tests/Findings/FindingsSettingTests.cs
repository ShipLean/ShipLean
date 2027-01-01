using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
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

namespace ShipLean.WebApi.Tests.Findings;

// The Findings switch and app name on a project's General settings. Joel is the admin, Priya a member.
[TestFixture]
public class FindingsSettingTests : ApiFixture
{
    private const string Taken = "Another project already collects findings for this app name.";

    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<ProjectGeneralSettings> LoadAsync(ArrangedProject project)
        => (await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings")).General;

    private async Task<HttpResponseMessage> PutAsync(ArrangedProject project, bool? enabled, string? appName, string? projectName = null, ApiClient? api = null)
    {
        var loaded = await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");
        var general = loaded.General;
        return await (api ?? Api).PutJsonAsync(
            $"api/projects/{project.Id}/settings",
            JsonSerializer.SerializeToElement(
                new ProjectSettingsRequest(
                    new ProjectGeneralRequest(general.Key, projectName ?? general.Name, general.Description, general.WorkingDays, general.AgentConnectionId, general.RepoUrl, general.RepoBaseBranch)
                    {
                        FindingsEnabled = enabled,
                        FindingsAppName = appName,
                    },
                    [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
                    loaded.Sprints,
                    new StateChanges([], [], [], [])),
                WireOptions));
    }

    private async Task SaveAsync(ArrangedProject project, bool? enabled, string? appName, string? projectName = null)
    {
        using var response = await PutAsync(project, enabled, appName, projectName);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task FindingsSetting_WhenAdminTurnsItOnWithoutAName_ShouldSaveTheProjectsOwnName()
    {
        var project = await ArrangeAsync();
        var before = await LoadAsync(project);
        (before.FindingsEnabled, before.FindingsAppName).ShouldBe((false, (string?)null));

        await SaveAsync(project, true, "  ", $"  Notes {project.Key}  ");

        var saved = await LoadAsync(project);
        (saved.FindingsEnabled, saved.FindingsAppName).ShouldBe((true, (string?)$"Notes {project.Key}"));
        (await Api.GetAsync<List<ProjectSummaryDto>>("api/projects")).Single(p => p.Id == project.Id).FindingsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task FindingsSetting_WhenTheNameHasSpacesAround_ShouldTrimIt()
    {
        var project = await ArrangeAsync();

        await SaveAsync(project, true, $"  App {project.Key} \t");

        (await LoadAsync(project)).FindingsAppName.ShouldBe($"App {project.Key}");
    }

    [Test]
    public async Task FindingsSetting_WhenAnotherProjectUsesTheNameInOtherCase_ShouldRefuseOnFindingsAppName()
    {
        var first = await ArrangeAsync();
        var second = await ArrangeAsync();
        await SaveAsync(first, true, $"Example App {first.Key}");

        using var response = await PutAsync(second, true, $"example app {first.Key}".ToUpperInvariant());

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "findingsAppName", Taken));
        (await LoadAsync(second)).FindingsEnabled.ShouldBeFalse();
    }

    // The other save has written its row but not committed, so the check can't see it: the index is what refuses.
    [Test]
    public async Task FindingsSetting_WhenAnotherSaveTakesTheNameAtTheSameTime_ShouldRefuseOnFindingsAppName()
    {
        var first = await ArrangeAsync();
        var second = await ArrangeAsync();
        var name = $"Raced {first.Key}";
        await using var other = await OpenDatabaseAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await other.ExecuteAsync("UPDATE project SET findings_enabled = true, findings_app_name = @name WHERE id = @Id", new { name, first.Id }, transaction);

        var pending = PutAsync(second, true, name);
        await using (var watcher = await OpenDatabaseAsync())
        {
            await WaitForALockWaiterAsync(watcher);
        }

        await transaction.CommitAsync();
        using var response = await pending;

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "findingsAppName", Taken));
    }

    [Test]
    public async Task FindingsSetting_WhenTheOtherProjectHasFindingsOff_ShouldAllowTheName()
    {
        var first = await ArrangeAsync();
        var second = await ArrangeAsync();
        var name = $"Shared {first.Key}";
        await SaveAsync(first, true, name);
        await SaveAsync(first, false, null);

        await SaveAsync(second, true, name);

        (await LoadAsync(second)).FindingsAppName.ShouldBe(name);
    }

    [Test]
    public async Task FindingsSetting_WhenTheNameWasTakenWhileOff_ShouldNeedANewNameToTurnOn()
    {
        var first = await ArrangeAsync();
        var second = await ArrangeAsync();
        var name = $"Lost {first.Key}";
        await SaveAsync(first, true, name);
        await SaveAsync(first, false, null);
        await SaveAsync(second, true, name);

        using (var response = await PutAsync(first, true, null))
        {
            var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
            (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "findingsAppName", Taken));
        }

        await SaveAsync(first, null, null, "Renamed while off");
        var off = await LoadAsync(first);
        (off.Name, off.FindingsEnabled, off.FindingsAppName).ShouldBe(("Renamed while off", false, (string?)name));

        await SaveAsync(first, true, $"New {first.Key}");

        var on = await LoadAsync(first);
        (on.FindingsEnabled, on.FindingsAppName).ShouldBe((true, (string?)$"New {first.Key}"));
    }

    [Test]
    public async Task FindingsSetting_WhenTurnedOffAndOnAgain_ShouldKeepTheName()
    {
        var project = await ArrangeAsync();
        var name = $"Kept {project.Key}";
        await SaveAsync(project, true, name);

        await SaveAsync(project, false, null);
        var off = await LoadAsync(project);
        await SaveAsync(project, true, null);

        (off.FindingsEnabled, off.FindingsAppName).ShouldBe((false, (string?)name));
        var on = await LoadAsync(project);
        (on.FindingsEnabled, on.FindingsAppName).ShouldBe((true, (string?)name));
    }

    [Test]
    public async Task FindingsSetting_WhenAMemberSaves_ShouldBeForbidden()
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, true, $"Member {project.Key}", api: Api.ActingAs(TestUser.Priya));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await LoadAsync(project)).FindingsEnabled.ShouldBeFalse();
    }

    // The 60th character would be the first half of a surrogate pair, so the cut comes before it.
    [Test]
    public async Task FindingsSetting_WhenTheProjectsNameIsTooLong_ShouldCutIt()
    {
        var project = await ArrangeAsync();
        var start = project.Key + new string('a', 55);

        await SaveAsync(project, true, null, $"{start}\u0007😀 and more");

        (await LoadAsync(project)).FindingsAppName.ShouldBe(start);
    }

    [Test]
    public async Task FindingsSetting_WhenTheNameIsSixtyCharacters_ShouldSaveIt()
    {
        var project = await ArrangeAsync();
        var name = project.Key.PadRight(60, 'a');

        await SaveAsync(project, true, name);

        (await LoadAsync(project)).FindingsAppName.ShouldBe(name);
    }

    [TestCase("a name that is exactly sixty-one characters long: one too big")]
    [TestCase("two\nlines")]
    public async Task FindingsSetting_WhenTheNameBreaksTheRules_ShouldRefuseOnFindingsAppName(string name)
    {
        var project = await ArrangeAsync();

        using var response = await PutAsync(project, true, name);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "findingsAppName"));
    }

    [Test]
    public async Task FindingsSetting_WhenLeftOutOfTheBody_ShouldKeepTheSavedValues()
    {
        var project = await ArrangeAsync();
        var name = $"Saved {project.Key}";
        await SaveAsync(project, true, name);

        await SaveAsync(project, null, null, "Renamed afterwards");

        var saved = await LoadAsync(project);
        (saved.Name, saved.FindingsEnabled, saved.FindingsAppName).ShouldBe(("Renamed afterwards", true, (string?)name));
    }

    [Test]
    public async Task FindingsSetting_WhenChangedUnchangedOrOmitted_ShouldTrackOnlyTheChangesWithoutTheName()
    {
        var project = await ArrangeAsync();

        await SaveAsync(project, true, $"Tracked {project.Key}");
        await SaveAsync(project, true, null);
        await SaveAsync(project, null, null);
        await SaveAsync(project, false, null);

        var changes = Recorder.Events.Where(e => e.Name == UsageEventNames.FindingsSettingChanged && e.ProjectId == project.Id).ToList();
        changes.Select(e => e.Properties[UsageProps.Enabled]).ShouldBe([true, false]);
        changes.ShouldAllBe(e => e.Properties.Count == 1 && e.Source == "api:ProjectSettings.Put");
    }

    // Polls the server (each poll is a round trip, no sleep) until another backend waits on a lock.
    private static async Task WaitForALockWaiterAsync(NpgsqlConnection watcher)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!timeout.IsCancellationRequested)
        {
            if (await watcher.ExecuteScalarAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND pid <> pg_backend_pid())"))
            {
                return;
            }

            await Task.Yield();
        }

        throw new TimeoutException("The settings save never waited on the app name's index.");
    }
}
