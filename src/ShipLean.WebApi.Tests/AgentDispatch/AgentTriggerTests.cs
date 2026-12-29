using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Projects;
using ShipLean.WebApi.Features.ProjectSettings;
using ShipLean.WebApi.Tests.Sprints.Api;
using ShipLean.WebApi.Tests.WorkItems.Store;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.Mcp;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch;

// The trigger on real writes. The host's own subscriber is removed and the test subscribes the same AgentTrigger itself, so a
// test can wait for exactly the event it caused: the bus delivers in publish order and the probe signals after the trigger ran.
[TestFixture]
public class AgentTriggerTests : ApiFixture
{
    private readonly Channel<(ProjectEvent Event, Exception? Failure)> _handled = Channel.CreateUnbounded<(ProjectEvent, Exception?)>();
    private IDisposable _probe = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));

    [OneTimeSetUp]
    public void Probe()
    {
        var trigger = Host.Services.GetRequiredService<AgentTrigger>();
        _probe = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(null, async projectEvent =>
        {
            Exception? failure = null;
            try
            {
                await trigger.HandleAsync(projectEvent, CancellationToken.None);
            }
            catch (Exception failed)
            {
                failure = failed;
            }

            _handled.Writer.TryWrite((projectEvent, failure));
        });
    }

    [OneTimeTearDown]
    public void StopProbe() => _probe.Dispose();

    private async Task HandledAsync<T>(Guid workItemId) where T : ProjectEvent
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (true)
        {
            var (projectEvent, failure) = await _handled.Reader.ReadAsync(timeout.Token);
            if (failure is not null)
            {
                throw failure;
            }

            if (projectEvent is T && Id(projectEvent) == workItemId)
            {
                return;
            }
        }
    }

    private static Guid Id(ProjectEvent projectEvent) => projectEvent switch
    {
        WorkItemCreated c => c.Id,
        WorkItemMoved m => m.Id,
        WorkItemUpdated u => u.Id,
        _ => Guid.Empty,
    };

    [Test]
    public async Task Move_WhenATransitionMatches_ShouldOpenOneSessionWithItsPromptAndQueueOneCreatedDelivery()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Project.State(WorkItemTypeId.Story, "New"), arranged.Active, "Plan the <work>.");
        var item = await arranged.CreateItemAsync(Api);
        await HandledAsync<WorkItemCreated>(item.Id);
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        var session = (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
        session.State.ShouldBe("submitted");
        session.ConnectionId.ShouldBe(arranged.ConnectionId!.Value);
        session.CreatedBy.ShouldBe(SeedIds.Users.Joel);
        session.RepoUrl.ShouldBe("https://github.com/ShipLean/ShipLean.git");
        session.BaseBranch.ShouldBe("develop");
        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        (delivery.Action, delivery.Seq, delivery.Status, delivery.Attempts).ShouldBe(("created", 1, "pending", 0));
        var body = AgentDispatchArrange.BodyOf(delivery);
        body["action"]!.GetValue<string>().ShouldBe("created");
        body["type"]!.GetValue<string>().ShouldBe("AgentSessionEvent");
        body["appUserId"]!.GetValue<string>().ShouldBe(arranged.ConnectionId.Value.ToString());
        body["agentSession"]!["id"]!.GetValue<string>().ShouldBe(session.Id.ToString());
        body["agentSession"]!["issue"]!["identifier"]!.GetValue<string>().ShouldBe(item.Key);
        var prompt = body["promptContext"]!.GetValue<string>();
        prompt.ShouldContain("https://github.com/ShipLean/ShipLean.git");
        prompt.ShouldContain("Plan the &lt;work&gt;.");
    }

    [Test]
    public async Task Move_WhenAnExactAndAnAnyTransitionBothMatch_ShouldRunOnlyTheExactOne()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active, "From anywhere.");
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Project.State(WorkItemTypeId.Story, "New"), arranged.Active, "From new.");
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        var prompt = AgentDispatchArrange.BodyOf(delivery)["promptContext"]!.GetValue<string>();
        prompt.ShouldContain("From new.");
        prompt.ShouldNotContain("From anywhere.");
    }

    [Test]
    public async Task Move_WhenAnExactTransitionHasNoAgentAction_ShouldStillRunTheAnyTransition()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active, "From anywhere.");
        var exact = await AgentDispatchArrange.AddTransitionAsync(
            database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Project.State(WorkItemTypeId.Story, "New"), arranged.Active, "From new.");
        await database.ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{transitions}', (SELECT jsonb_agg(CASE WHEN t->>'id' = @id THEN jsonb_set(t, '{actions}', '[]') ELSE t END) FROM jsonb_array_elements(settings->'transitions') t)) WHERE project_id = @project AND level = 'stories'",
            new { id = exact.Id, project = arranged.Project.Id });
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        AgentDispatchArrange.BodyOf(delivery)["promptContext"]!.GetValue<string>().ShouldContain("From anywhere.");
    }

    [Test]
    public async Task Move_WhenAFeatureTransitionMatchesOnTheFeaturesBoard_ShouldOpenASession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var active = arranged.Project.State(WorkItemTypeId.Feature, "Active");
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Feature, arranged.Project.State(WorkItemTypeId.Feature, "New"), active, "Plan the feature.");
        var item = await arranged.CreateItemAsync(Api, type: "feature");

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        AgentDispatchArrange.BodyOf(delivery)["promptContext"]!.GetValue<string>().ShouldContain("Plan the feature.");
    }

    [TestCase("epic")]
    [TestCase("task")]
    public async Task Move_WhenTheItemIsAnEpicOrATask_ShouldOpenNoSession(string type)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Feature, null, arranged.Project.State(WorkItemTypeId.Feature, "Active"));
        var item = await arranged.CreateItemAsync(Api, type: type);
        var active = arranged.Project.State(Enum.Parse<WorkItemTypeId>(type, ignoreCase: true), "Active");

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenAnAnyTransitionMatches_ShouldFireFromAnyState()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active, "From anywhere.");
        var item = await arranged.CreateItemAsync(Api, arranged.Resolved);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        AgentDispatchArrange.BodyOf(delivery)["promptContext"]!.GetValue<string>().ShouldContain("From anywhere.");
    }

    [Test]
    public async Task Move_WhenTheTransitionIsInvalid_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Resolved, arranged.Active);
        var item = await arranged.CreateItemAsync(Api, arranged.Resolved);
        await HandledAsync<WorkItemCreated>(item.Id);
        await database.ExecuteAsync("UPDATE state SET archived_at = now() WHERE id = @id", new { id = arranged.Resolved });

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenNoTransitionMatches_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Create_WhenIntoAStateATransitionTargets_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);

        var item = await arranged.CreateItemAsync(Api, arranged.Active);
        await HandledAsync<WorkItemCreated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenTheTransitionIsForABugAndTheItemIsAStory_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Bug, null, arranged.Project.State(WorkItemTypeId.Bug, "Active"));
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenAColumnDragChangesTheState_ShouldOpenASession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Project.State(WorkItemTypeId.Story, "New"), arranged.Active);
        var item = await arranged.CreateItemAsync(Api);
        var boardId = await database.ExecuteScalarAsync<Guid>("SELECT id FROM board WHERE project_id = @id AND level = 'stories'", new { id = arranged.Project.Id });

        using var response = await Api.PostJsonAsync($"api/boards/{boardId}/moves", new { itemId = item.Id, expectedRevision = item.Revision, columnId = "col-doing", done = false });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await database.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @id", new { id = item.Id })).ShouldBe(arranged.Active);
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem().State.ShouldBe("submitted");
    }

    [Test]
    public async Task Trigger_WhenAReorderIsPublishedAfterAStateMove_ShouldOpenNoSecondSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);
        var moved = await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed', ended_at = now() WHERE work_item_id = @id", new { id = item.Id });

        // A re-order inside the column publishes a move that names the revision of the earlier state change.
        await RunAsync(new WorkItemMoved(arranged.Project.Id, item.Id, moved.Revision, "col-doing", false, null, null, arranged.Active, null));

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Move_WhenASessionIsLive_ShouldNotOpenAnotherUntilItEnds()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);
        var moved = await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);
        using var refused = await Api.PatchJsonAsync(
            $"api/work-items/{item.Id}", new { expectedRevision = moved.Revision, changes = new { state = new { value = arranged.Resolved } } });

        var text = await refused.Content.ReadAsStringAsync();
        (refused.StatusCode, text.Contains("state_locked", StringComparison.Ordinal)).ShouldBe((HttpStatusCode.Conflict, true), text);
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
        (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed', ended_at = now() WHERE work_item_id = @id", new { id = item.Id });
        var out2 = await AgentDispatchArrange.MoveAsync(Api, item.Id, moved.Revision, arranged.Resolved);
        await HandledAsync<WorkItemUpdated>(item.Id);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, out2.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).Count.ShouldBe(2);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task Move_WhenTheProjectHasNoConnectionOrNoRepository_ShouldOpenNoSession(bool connection, bool repository)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api, connection, repository);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
        (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenTheConnectionIsArchived_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        await database.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @id", new { id = arranged.ConnectionId });
        var item = await arranged.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenTheRevisionIsAnImport_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        await StoreMoveAsync(item.Id, item.Revision, arranged.Active, new WriteOptions(null, RevisionOrigin.Jira));
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await RunCountAsync(database, item.Id)).ShouldBe(0);
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenAnImportedItemIsCreated_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await ArrangeItemAsync(database, arranged);
        await database.ExecuteAsync("UPDATE work_item SET original_system = 'jira', original_system_id = 'ABC-1' WHERE id = @item", new { item });

        await RunAsync(new WorkItemCreated(arranged.Project.Id, item, "X-1", WorkItemTypeId.Story, null));

        (await AgentDispatchArrange.SessionsAsync(database, item)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenTheRevisionIsAWebhookWithNoPerson_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        await StoreMoveAsync(item.Id, item.Revision, arranged.Active, WriteOptions.FromWebhook("GitHub acme/api#12"));
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await RunCountAsync(database, item.Id)).ShouldBe(0);
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenTheRevisionDidNotChangeTheState_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await ArrangeItemAsync(database, arranged);
        await new RevisionBuilder(item).WithChangedBy(SeedIds.Users.Joel).WithChanges("""[{"field":"title","from":"a","to":"b"}]""").InsertAsync(database);

        await RunAsync(new WorkItemUpdated(arranged.Project.Id, item, 2, ["title"], false));

        (await AgentDispatchArrange.SessionsAsync(database, item)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenTheStateChangeIsOld_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        // A person's move, written by a store whose clock is an hour behind: the claim is too old to start.
        await StoreMoveAsync(item.Id, item.Revision, arranged.Active, WriteOptions.User, time: new HourAgo());
        var claimed = await database.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM automation_run WHERE work_item_id = @Id AND status = 'claimed'", new { item.Id });
        claimed.ShouldBe(1);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenAPersonChangedTheStateIntoATargetState_ShouldOpenASessionForThem()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        await StoreMoveAsync(item.Id, item.Revision, arranged.Active, WriteOptions.User, SeedIds.Users.Priya);
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem().CreatedBy.ShouldBe(SeedIds.Users.Priya);
    }

    [Test]
    public async Task Trigger_WhenTheRevisionMovedTheItemIntoAnUntargetedStateButItIsTargetedNow_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);
        var moved = await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Resolved);
        await HandledAsync<WorkItemUpdated>(item.Id);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);

        await RunAsync(new WorkItemUpdated(arranged.Project.Id, item.Id, moved.Revision, ["state"], false));

        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Trigger_WhenAnAgentOrABulkWriteOrAWebhookMovedTheItem_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var agent = new SettableCurrentAgent();
        agent.ActAs("Claude Code", "claude.ai", true);
        foreach (var (options, actingAgent) in new[]
        {
            (WriteOptions.User, agent),
            (WriteOptions.User with { Bulk = true }, new SettableCurrentAgent()),
            (WriteOptions.FromWebhook("GitHub acme/api#12"), new SettableCurrentAgent()),
        })
        {
            var item = await arranged.CreateItemAsync(Api);

            await StoreMoveAsync(item.Id, item.Revision, arranged.Active, options, agent: actingAgent);
            await HandledAsync<WorkItemUpdated>(item.Id);

            (await RunCountAsync(database, item.Id)).ShouldBe(0);
            (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Settings_WhenRemovingAStateRemapsItemsIntoATargetedOne_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api, arranged.Resolved);
        await HandledAsync<WorkItemCreated>(item.Id);
        var wire = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
        var loaded = await Api.GetAsync<ProjectSettingsDto>($"api/projects/{arranged.Project.Id}/settings");
        var request = new ProjectSettingsRequest(
            new ProjectGeneralRequest(loaded.General.Key, loaded.General.Name, loaded.General.Description, loaded.General.WorkingDays),
            [.. loaded.Members.Select(m => new MemberPut(m.Email, m.Role))],
            loaded.Sprints,
            new StateChanges([], [], [], [new StateRemove(arranged.Resolved, arranged.Active)]));

        using var response = await Api.PutJsonAsync($"api/projects/{arranged.Project.Id}/settings", JsonSerializer.SerializeToElement(request, wire));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await HandledAsync<WorkItemUpdated>(item.Id);

        (await database.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @id", new { id = item.Id })).ShouldBe(arranged.Active);
        (await database.ExecuteScalarAsync<bool>("SELECT bulk FROM revision WHERE work_item_id = @id AND rev = 2", new { id = item.Id })).ShouldBeTrue();
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    private static Task<Guid> ArrangeItemAsync(Npgsql.NpgsqlConnection database, AgentDispatchArrange arranged)
        => new WorkItemBuilder(arranged.Project.Id).WithState(arranged.Active).InsertAsync(database);

    // A real write through the store, for the sources the API of a signed-in person cannot be.
    private async Task StoreMoveAsync(
        Guid itemId, int revision, Guid stateId, WriteOptions options, Guid? userId = null, SettableCurrentAgent? agent = null, TimeProvider? time = null)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        object[] given = [new FixedCurrentUser(userId ?? SeedIds.Users.Joel), agent ?? new SettableCurrentAgent()];
        var store = ActivatorUtilities.CreateInstance<WorkItemStore>(scope.ServiceProvider, time is null ? given : [.. given, time]);
        await store.PatchAsync(itemId, new WorkItemPatch(revision, new WorkItemChanges { State = new(stateId) }), options);
    }

    private static Task<int> RunCountAsync(Npgsql.NpgsqlConnection database, Guid itemId)
        => database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM automation_run WHERE work_item_id = @itemId", new { itemId });

    private Task RunAsync(ProjectEvent projectEvent) => Host.Services.GetRequiredService<AgentTrigger>().HandleAsync(projectEvent, CancellationToken.None);

    private sealed class HourAgo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow().AddHours(-1);
    }
}
