using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Identity;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Taskboard;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The one response of each screen carries the state lock, and reads it in one query. A Feature and a Bug under it are held by a
// run, a second Feature and Bug are not; both bugs are in a sprint of their own.
public class StateLockViewsTests : ApiFixture
{
    private static readonly string Ship = $"api/projects/{SeedIds.Projects.Ship}";

    private Guid _sprint;
    private Item _lockedFeature = null!;
    private Item _lockedBug = null!;
    private Item _freeFeature = null!;
    private Item _freeBug = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _sprint = await TaskboardArrangement.InsertSprintAsync(connection, SeedIds.Projects.Ship, "Locks", 100);
        var featureColumn = await FirstColumnAsync(connection, SeedIds.Boards.ShipFeatures);
        var storyColumn = await FirstColumnAsync(connection, SeedIds.Boards.ShipStories);
        _lockedFeature = await InsertAsync(connection, Feature("Locked feature", featureColumn));
        _freeFeature = await InsertAsync(connection, Feature("Free feature", featureColumn));
        _lockedBug = await InsertAsync(connection, Bug("Locked bug", _lockedFeature.Id, storyColumn));
        _freeBug = await InsertAsync(connection, Bug("Free bug", _lockedFeature.Id, storyColumn));
        await new AutomationRunRows(_lockedFeature.Id).InsertAsync(connection);
        await new AutomationRunRows(_lockedBug.Id).InsertAsync(connection);
    }

    [TestCase("stories board")]
    [TestCase("features board")]
    [TestCase("taskboard")]
    [TestCase("feature board")]
    [TestCase("backlog list")]
    [TestCase("tree")]
    [TestCase("planning")]
    [TestCase("features backlog")]
    [TestCase("features tree")]
    [TestCase("sprint list")]
    [TestCase("item")]
    [TestCase("feature item")]
    [TestCase("item by key")]
    public async Task Views_WhenAnItemIsLocked_ShouldCarryTheLock(string screen)
    {
        var (url, locked, _) = Screen(screen);

        var locks = LocksOf(await Api.GetAsync<JsonElement>(url), locked.Id);

        locks.ShouldNotBeEmpty();
        locks.ShouldAllBe(l => l.ValueKind == JsonValueKind.Object
            && l.GetProperty("agentName").GetString() == "The agent"
            && l.GetProperty("phase").GetString() == "starting");
    }

    [TestCase("stories board")]
    [TestCase("features board")]
    [TestCase("taskboard")]
    [TestCase("feature board")]
    [TestCase("backlog list")]
    [TestCase("tree")]
    [TestCase("planning")]
    [TestCase("features backlog")]
    [TestCase("features tree")]
    [TestCase("sprint list")]
    [TestCase("item")]
    [TestCase("feature item")]
    [TestCase("item by key")]
    public async Task Views_WhenNothingIsLocked_ShouldCarryNull(string screen)
    {
        // The feature board shows one Feature's rows, so its free item is the other bug of the locked Feature.
        var (url, _, free) = Screen(screen, ofFreeItem: true);

        var locks = LocksOf(await Api.GetAsync<JsonElement>(url), free.Id);

        locks.ShouldNotBeEmpty();
        locks.ShouldAllBe(l => l.ValueKind == JsonValueKind.Null);
    }

    [TestCase("stories board")]
    [TestCase("features board")]
    [TestCase("taskboard")]
    [TestCase("feature board")]
    [TestCase("backlog list")]
    [TestCase("tree")]
    [TestCase("planning")]
    [TestCase("features backlog")]
    [TestCase("features tree")]
    [TestCase("sprint list")]
    [TestCase("item")]
    public async Task Views_WhenSeveralItemsAreShown_ShouldReadLocksOnce(string screen)
    {
        var reads = await CountLockReadsAsync(Screen(screen).Url);

        reads.ShouldBe(1);
    }

    [Test]
    public async Task BoardView_WhenFiftyCards_ShouldReadLocksOnce()
    {
        await using var connection = await OpenDatabaseAsync();
        var column = await FirstColumnAsync(connection, SeedIds.Boards.ShipStories);
        var ids = new List<Guid>();
        for (var i = 0; i < 50; i++)
        {
            var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithTitle($"Card {i}").WithBoardPosition(column).InsertAsync(connection);
            await new AutomationRunRows(id).InsertAsync(connection);
            ids.Add(id);
        }
        var url = $"api/boards/{SeedIds.Boards.ShipStories}";

        var reads = await CountLockReadsAsync(url);
        var view = await Api.GetAsync<JsonElement>(url);

        reads.ShouldBe(1);
        ids.Count(id => LocksOf(view, id).Any(l => l.ValueKind == JsonValueKind.Object)).ShouldBe(50);
    }

    [Test]
    public async Task ItemRead_WhenNoUserIsSignedIn_ShouldStillCarryTheLock()
    {
        using var scope = Host.Services.CreateScope();
        var reads = scope.ServiceProvider.GetRequiredService<WorkItemReads>();

        var item = await reads.GetAsync(_lockedBug.Id);

        item.StateLock.ShouldNotBeNull().AgentName.ShouldBe("The agent");
    }

    private static WorkItemBuilder Feature(string title, string column)
        => new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle(title).WithBoardPosition(column);

    private WorkItemBuilder Bug(string title, Guid parent, string column)
        => new WorkItemBuilder(SeedIds.Projects.Ship).WithType("bug").WithTitle(title).WithParent(parent).WithSprint(_sprint).WithPoints(1).WithBoardPosition(column);

    private static Task<string> FirstColumnAsync(NpgsqlConnection connection, Guid boardId)
        => connection.QuerySingleAsync<string>("SELECT settings->'columns'->0->>'id' FROM board WHERE id = @boardId", new { boardId });

    private static async Task<Item> InsertAsync(NpgsqlConnection connection, WorkItemBuilder builder)
    {
        var id = await builder.InsertAsync(connection);
        return new Item(id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    // The screen's one request, and the held and free items it shows.
    private (string Url, Item Locked, Item Free) Screen(string screen, bool ofFreeItem = false)
    {
        var bugs = (_lockedBug, _freeBug);
        var features = (_lockedFeature, _freeFeature);
        var (url, (locked, free)) = screen switch
        {
            "stories board" => ($"api/boards/{SeedIds.Boards.ShipStories}", bugs),
            "features board" => ($"api/boards/{SeedIds.Boards.ShipFeatures}", features),
            "taskboard" => ($"api/sprints/{_sprint}/taskboard", bugs),
            "feature board" => ($"{Ship}/work-items/by-key/{_lockedFeature.Key}/feature-board", bugs),
            "backlog list" => ($"{Ship}/backlog?mode=list", bugs),
            "tree" => ($"{Ship}/backlog?mode=tree", bugs),
            "planning" => ($"{Ship}/backlog?mode=planning", bugs),
            "features backlog" => ($"{Ship}/backlogs/features", features),
            "features tree" => ($"{Ship}/backlogs/features?mode=tree", features),
            "sprint list" => ($"{Ship}/work-items", bugs),
            "item" => ($"api/work-items/{(ofFreeItem ? _freeBug : _lockedBug).Id}", bugs),
            "feature item" => ($"api/work-items/{(ofFreeItem ? _freeFeature : _lockedFeature).Id}", features),
            "item by key" => ($"{Ship}/work-items/by-key/{(ofFreeItem ? _freeBug : _lockedBug).Key}", bugs),
            _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Not a screen."),
        };
        return (url, locked, free);
    }

    // The stateLock of every object in the response that is the item and has one to carry.
    private static List<JsonElement> LocksOf(JsonElement element, Guid itemId)
    {
        var found = new List<JsonElement>();
        Collect(element, itemId.ToString(), found);
        return found;
    }

    private static void Collect(JsonElement element, string itemId, List<JsonElement> found)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == itemId
                && element.TryGetProperty("stateLock", out var stateLock))
            {
                found.Add(stateLock);
            }

            foreach (var property in element.EnumerateObject())
            {
                Collect(property.Value, itemId, found);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
            {
                Collect(child, itemId, found);
            }
        }
    }

    // The commands on automation_run that one request ran. The listener hears every Npgsql command in the process, so the request
    // carries a trace started here and only that one is counted. The signed-in user is cached: forgotten first, as a fresh read.
    private async Task<int> CountLockReadsAsync(string url)
    {
        var commands = new ConcurrentBag<ActivityTraceId>();
        using var listener = new ActivityListener
        {
            // The request needs an activity of its own for the commands inside it to share a trace.
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.GetTagItem("db.query.text") is string query && query.Contains("automation_run", StringComparison.Ordinal))
                {
                    commands.Add(activity.TraceId);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        Host.Services.GetRequiredService<UserSessions>().Forget(SeedIds.Users.Joel);
        using var request = new Activity(nameof(CountLockReadsAsync)).Start();
        await Api.GetAsync<JsonElement>(url);

        return commands.Count(trace => trace == request.TraceId);
    }

    private sealed record Item(Guid Id, string Key);
}
