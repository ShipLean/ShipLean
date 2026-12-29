using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// Saving the states while an automation's agent holds an item. The runs are arranged by hand as fresh claims; the lock that
// reads them is the real one.
[TestFixture]
public class ProjectSettingsLockedItemTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    [Test]
    public async Task Settings_WhenARemovedStateHoldsALockedItem_ShouldRefuseAndNameIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var (project, active, target) = await ArrangeAsync(connection);
        var held = await ItemAsync(connection, project, active, held: true);
        var free = await ItemAsync(connection, project, active, held: false);

        using var response = await SaveAsync(project, new StateChanges([], [], [], [new StateRemove(active, target)]));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict);
        (error.Code, error.Error).ShouldBe((ApiErrorCodes.StateLocked, $"{held.Key} is locked while an agent works on it. Nothing was saved."));
        (await StateOfAsync(connection, free.Id)).ShouldBe(active);
        (await ArchivedAsync(connection, active)).ShouldBeFalse();
        (await NameAsync(connection, project)).ShouldNotBe("Saved");
    }

    [Test]
    public async Task Settings_WhenMoreThanTenItemsAreLocked_ShouldNameTenAndCountTheRest()
    {
        await using var connection = await OpenDatabaseAsync();
        var (project, active, _) = await ArrangeAsync(connection);
        var keys = new List<string>();
        foreach (var _ in Enumerable.Range(0, 12))
        {
            keys.Add((await ItemAsync(connection, project, active, held: true)).Key);
        }

        // The target is a state this save adds, so the refusal comes before the added states are written.
        var added = new StateAdd(Guid.NewGuid(), WorkItemTypeId.Story, "Doing", StateCategory.InProgress);

        using var response = await SaveAsync(project, new StateChanges([added], [], [], [new StateRemove(active, added.Id)]));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict);
        var named = string.Join(", ", keys.OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal).Take(10));
        error.Error.ShouldBe($"{named} and 2 more are locked while an agent works on them. Nothing was saved.");
        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM state WHERE id = @Id", new { added.Id })).ShouldBe(0);
    }

    [Test]
    public async Task Settings_WhenALockedItemIsInAnotherState_ShouldSave()
    {
        await using var connection = await OpenDatabaseAsync();
        var (project, active, target) = await ArrangeAsync(connection);
        var held = await ItemAsync(connection, project, project.State(WorkItemTypeId.Story, "Resolved"), held: true);
        var free = await ItemAsync(connection, project, active, held: false);

        using var response = await SaveAsync(project, new StateChanges([], [], [], [new StateRemove(active, target)]));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await StateOfAsync(connection, free.Id)).ShouldBe(target);
        (await StateOfAsync(connection, held.Id)).ShouldBe(project.State(WorkItemTypeId.Story, "Resolved"));
    }

    [Test]
    public async Task Settings_WhenAStateIsRenamedWhileLocked_ShouldSave()
    {
        await using var connection = await OpenDatabaseAsync();
        var (project, active, _) = await ArrangeAsync(connection);
        var held = await ItemAsync(connection, project, active, held: true);

        using var response = await SaveAsync(project, new StateChanges([], [new StateUpdate(active, "In work", StateCategory.InProgress)], [], []));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await connection.ExecuteScalarAsync<string>("SELECT name FROM state WHERE id = @active", new { active })).ShouldBe("In work");
        (await StateOfAsync(connection, held.Id)).ShouldBe(active);
    }

    private static async Task<(ArrangedProject Project, Guid Active, Guid Target)> ArrangeAsync(NpgsqlConnection connection)
    {
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        return (project, project.State(WorkItemTypeId.Story, "Active"), project.State(WorkItemTypeId.Story, "New"));
    }

    private static async Task<(Guid Id, string Key)> ItemAsync(NpgsqlConnection connection, ArrangedProject project, Guid state, bool held)
    {
        var id = await new WorkItemBuilder(project.Id).WithState(state).InsertAsync(connection);
        if (held)
        {
            await new AutomationRunRows(id).InsertAsync(connection);
        }

        return (id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private async Task<HttpResponseMessage> SaveAsync(ArrangedProject project, StateChanges states)
    {
        var loaded = await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");
        var request = new ProjectSettingsRequest(
            new ProjectGeneralRequest(loaded.General.Key, "Saved", loaded.General.Description, loaded.General.WorkingDays),
            [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
            loaded.Sprints,
            states);
        return await Api.PutJsonAsync($"api/projects/{project.Id}/settings", JsonSerializer.SerializeToElement(request, WireOptions));
    }

    private static Task<Guid> StateOfAsync(NpgsqlConnection connection, Guid item)
        => connection.QuerySingleAsync<Guid>("SELECT state_id FROM work_item WHERE id = @item", new { item });

    private static Task<bool> ArchivedAsync(NpgsqlConnection connection, Guid state)
        => connection.QuerySingleAsync<bool>("SELECT archived_at IS NOT NULL FROM state WHERE id = @state", new { state });

    private static Task<string> NameAsync(NpgsqlConnection connection, ArrangedProject project)
        => connection.QuerySingleAsync<string>("SELECT name FROM project WHERE id = @Id", new { project.Id });
}
