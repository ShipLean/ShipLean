using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// Switching a project between story points and tokens (C7). Each test has a project of its own. The store is wrapped as in
// ProjectSettingsAtomicSaveTests, so a test can write between the save's plan and its transaction.
[TestFixture]
public class EstimateUnitApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private static Func<Task>? _beforePatchMany;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.AddScoped<IWorkItemStore>(sp =>
        {
            var proxy = DispatchProxy.Create<IWorkItemStore, HookedStore>();
            ((HookedStore)(object)proxy).Inner = ActivatorUtilities.CreateInstance<WorkItemStore>(sp);
            return proxy;
        });

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [TearDown]
    public void ClearHook() => _beforePatchMany = null;

    private sealed record Item(decimal? Points, long? Estimate, string[] Tags, int Revision, Guid StateId);

    private async Task<ArrangedProject> ProjectAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<Guid> ItemAsync(ArrangedProject project, string[] tags, long? estimate = null, decimal? points = null, string state = "New", string type = "task")
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(project.Id).WithType(type).WithState(project.State(Enum.Parse<WorkItemTypeId>(type, true), state)).WithTags(tags);
        if (points is { } value)
        {
            builder.WithPoints(value);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { id, estimate });
        return id;
    }

    private async Task<Item> ReadAsync(Guid id)
    {
        await using var connection = await OpenDatabaseAsync();
        var row = await connection.QuerySingleAsync<(decimal? Points, long? Estimate, string[] Tags, int Revision, Guid StateId)>(
            "SELECT story_points, estimate_tokens, tags, revision, state_id FROM work_item WHERE id = @id", new { id });
        return new Item(row.Points, row.Estimate, row.Tags, row.Revision, row.StateId);
    }

    private Task<ProjectSettingsDto> SettingsAsync(ArrangedProject project) => Api.GetAsync<ProjectSettingsDto>($"api/projects/{project.Id}/settings");

    private async Task<HttpResponseMessage> PutAsync(ArrangedProject project, EstimateUnit? unit, StateChanges? changes = null, TestUser? user = null)
    {
        var loaded = await SettingsAsync(project);
        var request = new ProjectSettingsRequest(
            new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays),
            [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
            loaded.Sprints with { EstimateUnit = unit },
            changes ?? new StateChanges([], [], [], []));
        var client = user is null ? Api : Api.ActingAs(user);
        return await client.PutJsonAsync($"api/projects/{project.Id}/settings", JsonSerializer.SerializeToElement(request, WireOptions));
    }

    private async Task SwitchAsync(ArrangedProject project, EstimateUnit unit, StateChanges? changes = null)
    {
        using var response = await PutAsync(project, unit, changes);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<JsonElement> CountsAsync(ArrangedProject project) => await Api.GetAsync<JsonElement>($"api/projects/{project.Id}/estimate-switch");

    [Test]
    public async Task Switch_WhenItemsHaveContextTags_ShouldTurnThemIntoEstimatesAndRemoveTheTags()
    {
        var project = await ProjectAsync();
        var tagged = await ItemAsync(project, ["wave:1", "ctx:60k", "mine", "ctx:80k"]);
        var closed = await ItemAsync(project, ["ctx:5k"], state: "Closed", type: "story");
        var plain = await ItemAsync(project, ["mine"]);
        var moved = await ItemAsync(project, ["ctx:20k"], state: "Active");
        Usage.Clear();

        await SwitchAsync(project, EstimateUnit.Tokens, new StateChanges([], [], [], [new StateRemove(project.State(WorkItemTypeId.Task, "Active"), project.State(WorkItemTypeId.Task, "Resolved"))]));

        var first = await ReadAsync(tagged);
        first.Estimate.ShouldBe(60_000);
        first.Tags.ShouldBe(["wave:1", "mine"]);
        first.Revision.ShouldBe(2);
        (await ReadAsync(closed)).Estimate.ShouldBe(5_000);
        (await ReadAsync(plain)).Revision.ShouldBe(1);
        var both = await ReadAsync(moved);
        both.Estimate.ShouldBe(20_000);
        both.Tags.ShouldBeEmpty();
        both.StateId.ShouldBe(project.State(WorkItemTypeId.Task, "Resolved"));
        both.Revision.ShouldBe(2);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Tokens);
        var usage = await Usage.WaitForAsync(e => e.Name == "estimate_unit.setting_changed", TimeSpan.FromSeconds(10));
        usage.Properties["to"].ShouldBe("tokens");
    }

    [Test]
    public async Task Switch_WhenItemAlreadyHasAnEstimate_ShouldKeepIt()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"], estimate: 7);

        await SwitchAsync(project, EstimateUnit.Tokens);

        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBe(7);
        stored.Tags.ShouldBeEmpty();
    }

    [Test]
    public async Task Switch_WhenTagIsMalformed_ShouldLeaveIt()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:lots", "ctx:60", "CTX:6k"]);

        await SwitchAsync(project, EstimateUnit.Tokens);

        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBeNull();
        stored.Tags.ShouldBe(["ctx:lots", "ctx:60", "CTX:6k"]);
        stored.Revision.ShouldBe(1);
    }

    [Test]
    public async Task SwitchBack_WhenItemsHavePoints_ShouldShowThemAgainAndKeepTheEstimates()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"], points: 3, type: "story");

        await SwitchAsync(project, EstimateUnit.Tokens);
        await SwitchAsync(project, EstimateUnit.Points);

        var stored = await ReadAsync(item);
        stored.Points.ShouldBe(3);
        stored.Estimate.ShouldBe(60_000);
        stored.Revision.ShouldBe(2);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Points);
    }

    // Working days or holidays may have changed while there was no capacity to keep up to date.
    [Test]
    public async Task SwitchBack_WhenASprintHasCapacity_ShouldRecomputeIt()
    {
        var project = await ProjectAsync();
        var sprint = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date, capacity_velocity) VALUES (@sprint, @project, 'Capacity', current_date + 30, current_date + 43, 20)",
            new { sprint, project = project.Id });
        await connection.ExecuteAsync(
            "INSERT INTO sprint_capacity (id, sprint_id, user_id, capacity_points) VALUES (@id, @sprint, @user, 99)", new { id = Guid.NewGuid(), sprint, user = SeedIds.Users.Priya });
        await SwitchAsync(project, EstimateUnit.Tokens);

        await SwitchAsync(project, EstimateUnit.Points);

        (await connection.ExecuteScalarAsync<decimal>("SELECT capacity_points FROM sprint_capacity WHERE sprint_id = @sprint", new { sprint })).ShouldBe(20m);
    }

    // The blank state name is refused after the items were patched, inside the same transaction.
    [Test]
    public async Task Switch_WhenSaveFails_ShouldChangeNothing()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        Usage.Clear();

        using var response = await PutAsync(project, EstimateUnit.Tokens, new StateChanges([], [new StateUpdate(project.State(WorkItemTypeId.Story, "Resolved"), " ", StateCategory.Resolved)], [], []));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBeNull();
        stored.Tags.ShouldBe(["ctx:60k"]);
        stored.Revision.ShouldBe(1);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Points);
        Usage.Events.ShouldNotContain(e => e.Name == "estimate_unit.setting_changed");
    }

    [Test]
    public async Task Switch_WhenATaggedItemChangesDuringTheSave_ShouldRefuseAndChangeNothing()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        _beforePatchMany = async () =>
        {
            await using var connection = await OpenDatabaseAsync();
            await connection.ExecuteAsync("UPDATE work_item SET revision = revision + 1 WHERE id = @item", new { item });
        };

        using var response = await PutAsync(project, EstimateUnit.Tokens);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(item)).Tags.ShouldBe(["ctx:60k"]);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Points);
    }

    [Test]
    public async Task Switch_WhenAnItemIsTaggedDuringTheSave_ShouldRefuseAndChangeNothing()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        _beforePatchMany = () => ItemAsync(project, ["ctx:9k"]);

        using var response = await PutAsync(project, EstimateUnit.Tokens);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(item)).Tags.ShouldBe(["ctx:60k"]);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Points);
    }

    [Test]
    public async Task Switch_WhenNotAdmin_ShouldRefuse()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);

        using var put = await PutAsync(project, EstimateUnit.Tokens, user: TestUser.Priya);
        using var counts = await Api.ActingAs(TestUser.Priya).GetAsync($"api/projects/{project.Id}/estimate-switch");

        put.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        counts.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReadAsync(item)).Tags.ShouldBe(["ctx:60k"]);
    }

    [Test]
    public async Task Put_WhenUnitLeftOut_ShouldKeepIt()
    {
        var project = await ProjectAsync();
        await SwitchAsync(project, EstimateUnit.Tokens);
        var item = await ItemAsync(project, ["ctx:60k"]);

        using var response = await PutAsync(project, unit: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Tokens);
        (await ReadAsync(item)).Tags.ShouldBe(["ctx:60k"]);
    }

    [Test]
    public async Task Read_WhenProjectEstimatesInTokens_ShouldSayItInTheProjectAndTheList()
    {
        var project = await ProjectAsync();
        await SwitchAsync(project, EstimateUnit.Tokens);

        var byId = await Api.GetAsync<JsonElement>($"api/projects/{project.Id}");
        var byKey = await Api.GetAsync<JsonElement>($"api/projects/by-key/{project.Key}");
        var list = await Api.GetAsync<JsonElement>("api/projects");

        byId.GetProperty("estimateUnit").GetString().ShouldBe("tokens");
        byKey.GetProperty("estimateUnit").GetString().ShouldBe("tokens");
        list.EnumerateArray().Single(p => p.GetProperty("key").GetString() == project.Key).GetProperty("estimateUnit").GetString().ShouldBe("tokens");
    }

    [Test]
    public async Task Create_WhenCopiedFromATokenProject_ShouldEstimateInTokens()
    {
        var project = await ProjectAsync();
        await SwitchAsync(project, EstimateUnit.Tokens);

        using var response = await Api.PostJsonAsync("api/projects", new { key = "ZZTC", name = "Copy of tokens", workingDays = new[] { 1, 2 }, copyFromProjectId = project.Id });

        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(body);
        JsonDocument.Parse(body).RootElement.GetProperty("estimateUnit").GetString().ShouldBe("tokens");
        (await Api.GetAsync<JsonElement>("api/projects/by-key/ZZTC")).GetProperty("estimateUnit").GetString().ShouldBe("tokens");
    }

    [Test]
    public async Task Switch_When800ItemsAreTagged_ShouldFinish()
    {
        var project = await ProjectAsync();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO work_item (id, project_id, number, key, type, title, state_id, backlog_order, tags, created_by)
            SELECT gen_random_uuid(), @id, n, @key || '-' || n, 'task', 'Tagged ' || n, @state, '9' || lpad(n::text, 7, '0'), ARRAY['ctx:' || n || 'k'], @me
            FROM generate_series(1, 800) n
            """,
            new { id = project.Id, key = project.Key, state = project.State(WorkItemTypeId.Task, "New"), me = SeedIds.Users.Joel });

        await SwitchAsync(project, EstimateUnit.Tokens);

        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM work_item WHERE project_id = @id AND estimate_tokens = number * 1000 AND tags = '{}'", new { id = project.Id })).ShouldBe(800);
    }

    [Test]
    public async Task Counts_WhenAsked_ShouldMatchWhatASwitchChanges()
    {
        var project = await ProjectAsync();
        var items = new[]
        {
            await ItemAsync(project, ["ctx:60k"]),
            await ItemAsync(project, ["ctx:60k"], estimate: 5),
            await ItemAsync(project, ["ctx:lots"], points: 2),
            await ItemAsync(project, [], points: 3, type: "story"),
        };

        var counts = await CountsAsync(project);
        await SwitchAsync(project, EstimateUnit.Tokens);

        counts.GetProperty("taggedTasks").GetInt32().ShouldBe(2);
        counts.GetProperty("pointedItems").GetInt32().ShouldBe(2);
        var changed = 0;
        foreach (var id in items)
        {
            changed += (await ReadAsync(id)).Revision > 1 ? 1 : 0;
        }

        changed.ShouldBe(2);
    }

    [Test]
    public async Task Switch_WhenASaveRepeatingTheOldUnitIsInFlight_ShouldSurvive()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        _beforePatchMany = async () =>
        {
            _beforePatchMany = null;
            await SwitchAsync(project, EstimateUnit.Tokens);
        };

        using var response = await PutAsync(project, EstimateUnit.Points);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Tokens);
        (await ReadAsync(item)).Estimate.ShouldBe(60_000);
    }

    [Test]
    public async Task Switch_WhenTheSameSwitchCommitsDuringTheSave_ShouldRefuseAndConvertOnce()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        _beforePatchMany = async () =>
        {
            _beforePatchMany = null;
            await SwitchAsync(project, EstimateUnit.Tokens);
        };

        using var response = await PutAsync(project, EstimateUnit.Tokens);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Tokens);
        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBe(60_000);
        stored.Revision.ShouldBe(2);
    }

    // The hook moves the item without a new revision: what the save sees when it entered the removed state between the read of
    // the state moves and the read of the tagged items.
    [Test]
    public async Task Switch_WhenATaggedItemIsInARemovedStateButNotPlannedToMove_ShouldRefuseAndChangeNothing()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:60k"]);
        var active = project.State(WorkItemTypeId.Task, "Active");
        _beforePatchMany = async () =>
        {
            await using var connection = await OpenDatabaseAsync();
            await connection.ExecuteAsync("UPDATE work_item SET state_id = @active WHERE id = @item", new { active, item });
        };

        using var response = await PutAsync(project, EstimateUnit.Tokens, new StateChanges([], [], [], [new StateRemove(active, project.State(WorkItemTypeId.Task, "Resolved"))]));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stored = await ReadAsync(item);
        stored.Tags.ShouldBe(["ctx:60k"]);
        stored.StateId.ShouldBe(active);
        (await SettingsAsync(project)).Sprints.EstimateUnit.ShouldBe(EstimateUnit.Points);
    }

    [Test]
    public async Task Put_WhenTokensIsRepeated_ShouldConvertNothing()
    {
        var project = await ProjectAsync();
        await SwitchAsync(project, EstimateUnit.Tokens);
        var item = await ItemAsync(project, ["ctx:60k"]);

        await SwitchAsync(project, EstimateUnit.Tokens);

        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBeNull();
        stored.Tags.ShouldBe(["ctx:60k"]);
        stored.Revision.ShouldBe(1);
    }

    [Test]
    public async Task Switch_WhenItemHasAGoodAndAMalformedTag_ShouldRemoveOnlyTheGoodOne()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:lots", "ctx:60k"]);

        await SwitchAsync(project, EstimateUnit.Tokens);

        var stored = await ReadAsync(item);
        stored.Estimate.ShouldBe(60_000);
        stored.Tags.ShouldBe(["ctx:lots"]);
    }

    [Test]
    public async Task Switch_WhenATaggedItemAlsoMovesState_ShouldWriteOneRevisionWithBoth()
    {
        var project = await ProjectAsync();
        var item = await ItemAsync(project, ["ctx:20k"], state: "Active");

        await SwitchAsync(project, EstimateUnit.Tokens, new StateChanges([], [], [], [new StateRemove(project.State(WorkItemTypeId.Task, "Active"), project.State(WorkItemTypeId.Task, "Resolved"))]));

        await using var connection = await OpenDatabaseAsync();
        var revisions = (await connection.QueryAsync<string>("SELECT changes::text FROM revision WHERE work_item_id = @item AND rev > 1", new { item })).ToList();
        using var changes = JsonDocument.Parse(revisions.ShouldHaveSingleItem());
        changes.RootElement.EnumerateArray().Select(c => c.GetProperty("field").GetString()).ShouldBe(["state", "estimateTokens", "tags"], ignoreOrder: true);
    }

    public class HookedStore : DispatchProxy
    {
        public IWorkItemStore Inner { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod!.Name == nameof(IWorkItemStore.PatchManyAsync) && _beforePatchMany is { } hook
                ? Run(hook, targetMethod, args)
                : targetMethod.Invoke(Inner, args);

        private async Task<WriteManyOutcome> Run(Func<Task> hook, MethodInfo method, object?[]? args)
        {
            await hook();
            return await (Task<WriteManyOutcome>)method.Invoke(Inner, args)!;
        }
    }
}
