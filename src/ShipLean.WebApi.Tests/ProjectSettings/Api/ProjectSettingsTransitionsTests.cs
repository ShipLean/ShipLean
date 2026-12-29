using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Boards;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// A project-states save keeps the Stories board's transitions in step with the states it ends with: names refresh, a removed state
// leaves the transition Invalid, and a state with the same name (same type, any case) makes it valid again.
[TestFixture]
public class ProjectSettingsTransitionsTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<(ArrangedProject Project, Guid Active)> ArrangeAsync(WorkItemTypeId type = WorkItemTypeId.Story)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        var active = project.State(type, "Active");
        var transition = new TransitionJson("t1", type, new StateRefJson(project.State(type, "New"), "New"), new StateRefJson(active, "Active"), [new ActionJson("a1", "agent", "Do it", null)]);
        var settings = await ReadBoardAsync(connection, project.Id);
        await connection.ExecuteAsync(
            "UPDATE board SET settings = @settings::jsonb WHERE project_id = @id",
            new { id = project.Id, settings = JsonSerializer.Serialize(settings with { Transitions = [transition] }, PersistedJson.Options) });
        return (project, active);
    }

    private static async Task<BoardSettingsJson> ReadBoardAsync(System.Data.Common.DbConnection connection, Guid projectId)
        => JsonSerializer.Deserialize<BoardSettingsJson>(
            await connection.ExecuteScalarAsync<string>("SELECT settings::text FROM board WHERE project_id = @projectId", new { projectId }) ?? "", PersistedJson.Options)!;

    private async Task<TransitionJson> TransitionAsync(ArrangedProject project)
    {
        await using var connection = await OpenDatabaseAsync();
        return (await ReadBoardAsync(connection, project.Id)).Transitions.Single();
    }

    private async Task<bool> IsValidAsync(ArrangedProject project)
    {
        await using var connection = await OpenDatabaseAsync();
        var live = (await connection.QueryAsync<(Guid Id, string Type, string Name, string Category)>(
            "SELECT id, type, name, category FROM state WHERE project_id = @id AND archived_at IS NULL", new { id = project.Id }))
            .Select(s => new TransitionState(s.Id, Enum.Parse<WorkItemTypeId>(s.Type, true), s.Name, false, Enum.Parse<StateCategory>(s.Category, true))).ToList();
        return TransitionStates.IsValid(await TransitionAsync(project), live);
    }

    private async Task SaveAsync(ArrangedProject project, StateChanges changes)
    {
        var loaded = await Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");
        var request = new ProjectSettingsRequest(
            new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays),
            [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
            loaded.Sprints,
            changes);
        using var response = await Api.PutJsonAsync($"api/projects/{project.Id}/settings", JsonSerializer.SerializeToElement(request, WireOptions));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static StateChanges Rename(Guid state, string name) => new([], [new StateUpdate(state, name, StateCategory.InProgress)], [], []);

    private static StateChanges Remove(ArrangedProject project, WorkItemTypeId type, Guid state) => new([], [], [], [new StateRemove(state, project.State(type, "Resolved"))]);

    [Test]
    public async Task Settings_WhenAStateIsRenamed_ShouldRefreshTheTransitionName()
    {
        var (project, active) = await ArrangeAsync();

        await SaveAsync(project, Rename(active, "Doing"));

        var transition = await TransitionAsync(project);
        transition.To.ShouldBe(new StateRefJson(active, "Doing"));
        (await IsValidAsync(project)).ShouldBeTrue();
    }

    [Test]
    public async Task Settings_WhenAStateIsRemoved_ShouldKeepTheTransitionAsInvalid()
    {
        var (project, active) = await ArrangeAsync();

        await SaveAsync(project, Remove(project, WorkItemTypeId.Story, active));

        var transition = await TransitionAsync(project);
        transition.To.ShouldBe(new StateRefJson(active, "Active"));
        transition.Actions.Single().Prompt.ShouldBe("Do it");
        (await IsValidAsync(project)).ShouldBeFalse();
    }

    [TestCase("Active")]
    [TestCase("ACTIVE")]
    public async Task Settings_WhenAStateOfTheSameNameIsReAdded_ShouldBindTheTransitionToTheNewState(string name)
    {
        var (project, active) = await ArrangeAsync();
        await SaveAsync(project, Remove(project, WorkItemTypeId.Story, active));
        var fresh = Guid.NewGuid();

        await SaveAsync(project, new StateChanges([new StateAdd(fresh, WorkItemTypeId.Story, name, StateCategory.InProgress)], [], [], []));

        (await TransitionAsync(project)).To.StateId.ShouldBe(fresh);
        (await IsValidAsync(project)).ShouldBeTrue();
    }

    [Test]
    public async Task Settings_WhenAStateIsRemovedAndReAddedInOneSave_ShouldBindTheTransitionToTheNewState()
    {
        var (project, active) = await ArrangeAsync();
        var fresh = Guid.NewGuid();

        await SaveAsync(project, new StateChanges([new StateAdd(fresh, WorkItemTypeId.Story, "Active", StateCategory.InProgress)], [], [], [new StateRemove(active, fresh)]));

        (await TransitionAsync(project)).To.StateId.ShouldBe(fresh);
        (await IsValidAsync(project)).ShouldBeTrue();
    }

    [Test]
    public async Task Settings_WhenOnlyAnotherTypeHasAStateOfTheName_ShouldLeaveTheTransitionInvalid()
    {
        // Feature and Bug each have a live "Active" state of their own.
        var (project, active) = await ArrangeAsync();

        await SaveAsync(project, Remove(project, WorkItemTypeId.Story, active));

        (await TransitionAsync(project)).To.StateId.ShouldBe(active);
        (await IsValidAsync(project)).ShouldBeFalse();
    }

    [Test]
    public async Task Settings_WhenAnotherStateIsRenamedToTheMissingName_ShouldBindTheTransitionToIt()
    {
        var (project, active) = await ArrangeAsync();
        await SaveAsync(project, Remove(project, WorkItemTypeId.Story, active));
        var resolved = project.State(WorkItemTypeId.Story, "Resolved");

        await SaveAsync(project, new StateChanges([], [new StateUpdate(resolved, "Active", StateCategory.Resolved)], [], []));

        (await TransitionAsync(project)).To.ShouldBe(new StateRefJson(resolved, "Active"));
        (await IsValidAsync(project)).ShouldBeTrue();
    }

    // The save's bulk remap of a removed state's items is not a person starting them: the sprint rule skips it.
    [Test]
    public async Task Settings_WhenARemovedStatesItemsMoveFromProposedToInProgress_ShouldLeaveThemWithoutASprint()
    {
        var (project, _) = await ArrangeAsync();
        var proposed = project.State(WorkItemTypeId.Story, "New");
        var inProgress = project.State(WorkItemTypeId.Story, "Active");
        await using var connection = await OpenDatabaseAsync();
        var today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @projectId, 'Current', @start, @end)",
            new { id = Guid.NewGuid(), projectId = project.Id, start = today.AddDays(-3), end = today.AddDays(3) });
        var item = await new ShipLean.TestSupport.Builders.WorkItemBuilder(project.Id).WithType("story").WithState(proposed).InsertAsync(connection);

        await SaveAsync(project, new StateChanges([new StateAdd(Guid.NewGuid(), WorkItemTypeId.Story, "Backlog", StateCategory.Proposed)], [], [], [new StateRemove(proposed, inProgress)]));

        (await connection.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @item", new { item })).ShouldBe(inProgress);
        (await connection.ExecuteScalarAsync<Guid?>("SELECT sprint_id FROM work_item WHERE id = @item", new { item })).ShouldBeNull();
    }

    private async Task GiveFromsAsync(ArrangedProject project, params string[] names)
    {
        await using var connection = await OpenDatabaseAsync();
        var settings = await ReadBoardAsync(connection, project.Id);
        var froms = names.Select(n => new StateRefJson(project.State(WorkItemTypeId.Story, n), n)).ToList();
        var transition = settings.Transitions.Single() with { From = froms[0], Froms = froms };
        await connection.ExecuteAsync(
            "UPDATE board SET settings = @settings::jsonb WHERE project_id = @id",
            new { id = project.Id, settings = JsonSerializer.Serialize(settings with { Transitions = [transition] }, PersistedJson.Options) });
    }

    [Test]
    public async Task Settings_WhenOneOfSeveralFromsIsRemoved_ShouldKeepFiringFromTheOthers()
    {
        var (project, active) = await ArrangeAsync();
        await GiveFromsAsync(project, "New", "Resolved");
        var (first, resolved) = (project.State(WorkItemTypeId.Story, "New"), project.State(WorkItemTypeId.Story, "Resolved"));

        await SaveAsync(project, new StateChanges([], [], [], [new StateRemove(resolved, project.State(WorkItemTypeId.Story, "Closed"))]));

        var transition = await TransitionAsync(project);
        transition.Froms.ShouldBe([new StateRefJson(first, "New"), new StateRefJson(resolved, "Resolved")]);
        (await IsValidAsync(project)).ShouldBeTrue();
        await using var connection = await OpenDatabaseAsync();
        var states = (await connection.QueryAsync<(Guid Id, string Type, string Name, bool Archived, string Category)>(
            "SELECT id, type, name, archived_at IS NOT NULL AS archived, category FROM state WHERE project_id = @id", new { id = project.Id }))
            .Select(s => new TransitionState(s.Id, Enum.Parse<WorkItemTypeId>(s.Type, true), s.Name, s.Archived, Enum.Parse<StateCategory>(s.Category, true))).ToList();
        TransitionStates.Match([transition], states, WorkItemTypeId.Story, first, active).ShouldNotBeNull();
        TransitionStates.Match([transition], states, WorkItemTypeId.Story, resolved, active).ShouldBeNull();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Settings_WhenNothingAboutTransitionsChanged_ShouldNotAnnounceTheBoard(bool severalFroms)
    {
        var (project, active) = await ArrangeAsync();
        if (severalFroms)
        {
            await GiveFromsAsync(project, "New", "Resolved");
        }
        var before = JsonSerializer.Serialize(await TransitionAsync(project), PersistedJson.Options);
        var published = Channel.CreateUnbounded<BoardSettingsChanged>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(project.Id, e =>
        {
            if (e is BoardSettingsChanged changed)
            {
                published.Writer.TryWrite(changed);
            }
            return Task.CompletedTask;
        });

        await SaveAsync(project, new StateChanges([], [new StateUpdate(project.State(WorkItemTypeId.Story, "Closed"), "Done", StateCategory.Completed)], [], []));

        published.Reader.TryRead(out _).ShouldBeFalse();
        JsonSerializer.Serialize(await TransitionAsync(project), PersistedJson.Options).ShouldBe(before);
        // The listener does hear a save that changes a transition.
        await SaveAsync(project, Rename(active, "Doing"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        (await published.Reader.ReadAsync(timeout.Token)).Sections.ShouldBe(["transitions"]);
    }

    // Removing states and renaming another to a removed name can leave two transitions with one removed From and the same To.
    [Test]
    public async Task Settings_WhenTwoTransitionsEndUpSharingARemovedFrom_ShouldStillSaveTheBoard()
    {
        var (project, active) = await ArrangeAsync();
        var (spare, spare2) = (Guid.NewGuid(), Guid.NewGuid());
        await SaveAsync(project, new StateChanges(
            [new StateAdd(spare, WorkItemTypeId.Story, "Spare", StateCategory.Proposed), new StateAdd(spare2, WorkItemTypeId.Story, "Spare2", StateCategory.InProgress)], [], [], []));
        var (first, closed) = (project.State(WorkItemTypeId.Story, "New"), project.State(WorkItemTypeId.Story, "Closed"));
        Guid boardId;
        await using (var connection = await OpenDatabaseAsync())
        {
            boardId = await connection.ExecuteScalarAsync<Guid>("SELECT id FROM board WHERE project_id = @id AND level = 'stories'", new { id = project.Id });
        }
        var board = await GetBoardAsync(boardId);
        TransitionJson Make(string id, Guid to, string toName, params StateRefJson[] froms)
            => new(id, WorkItemTypeId.Story, froms[0], new StateRefJson(to, toName), [new ActionJson(id + "-a", "agent", "Do it", null)], froms);
        var both = new[]
        {
            Make("t1", spare2, "Spare2", new StateRefJson(first, "New"), new StateRefJson(spare, "Spare")),
            Make("t2", active, "Active", new StateRefJson(closed, "Closed"), new StateRefJson(spare, "Spare")),
        };
        await PutBoardAsync(boardId, board, board with { Transitions = both });
        await SaveAsync(project, new StateChanges([], [], [], [new StateRemove(spare, first)]));
        await SaveAsync(project, new StateChanges([], [], [], [new StateRemove(spare2, closed)]));
        await SaveAsync(project, Rename(active, "Spare2"));
        var repaired = await GetBoardAsync(boardId);
        repaired.Transitions.Select(t => t.To.StateId).ShouldBe([active, active]);
        repaired.Transitions.ShouldAllBe(t => t.Froms!.Any(f => f.StateId == spare));

        var saved = await PutBoardAsync(boardId, repaired, repaired with { TagColours = [new TagColourJson("Urgent", Swatch.Danger)] });

        saved.TagColours.Select(t => t.Tag).ShouldBe(["Urgent"]);
    }

    private async Task<BoardSettingsJson> GetBoardAsync(Guid boardId)
    {
        using var response = await Api.GetAsync($"api/boards/{boardId}/settings");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<BoardSettingsDto>(text, PersistedJson.Options)!.Settings;
    }

    private async Task<BoardSettingsJson> PutBoardAsync(Guid boardId, BoardSettingsJson basedOn, BoardSettingsJson edited)
    {
        using var response = await Api.PutJsonAsync($"api/boards/{boardId}/settings", JsonSerializer.SerializeToNode(new BoardSettingsPut(basedOn, edited), PersistedJson.Options));
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<BoardSettingsPutResult>(text, PersistedJson.Options)!.Board.Settings;
    }

    [Test]
    public async Task Settings_WhenTransitionsChange_ShouldPublishBoardSettingsChangedOncePerTouchedBoard()
    {
        var (project, active) = await ArrangeAsync();
        var published = Channel.CreateUnbounded<BoardSettingsChanged>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(project.Id, e =>
        {
            if (e is BoardSettingsChanged changed)
            {
                published.Writer.TryWrite(changed);
            }
            return Task.CompletedTask;
        });

        await SaveAsync(project, Rename(active, "Doing"));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var changed = await published.Reader.ReadAsync(timeout.Token);
        changed.Sections.ShouldBe(["transitions"]);
        await SaveAsync(project, new StateChanges([], [], [], []));
        published.Reader.TryRead(out _).ShouldBeFalse();
    }
}
