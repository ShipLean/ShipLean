using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Application.Features.Demos.Feature.Runs;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// A Feature's demo as the Demo page and the status-only reads give it, over rows written directly. Joel reads, with no zone, so in UTC.
// Dates that show in a label are in 2020, so their labels carry the year and never change.
[TestFixture]
public class FeatureDemoReadTests : ApiFixture
{
    private const string Said = "The local copy did not start: port 5432 is in use.";

    private static readonly DateTimeOffset Finished = new(2020, 10, 21, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Delivered = new(2020, 10, 22, 10, 40, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Asked = new(2020, 10, 22, 9, 52, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [SetUp]
    public async Task SetTheBaseUrlAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = 'https://planner.example.com'");
    }

    // A project with sprints off and, unless left out, an agent connection and a repository; and a Feature finished on 21 Oct 2020.
    private async Task<FeatureDemoArranged> ArrangeAsync(NpgsqlConnection database, bool agent = true)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: agent, repository: agent);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @Id", new { arranged.Project.Id });
        return await FeatureDemoRows.FinishedFeatureAsync(database, arranged.Project.Id, finishedAt: Finished);
    }

    private async Task<FeatureDemoDto> ReadAsync(FeatureDemoArranged feature)
    {
        using var response = await Api.ActingAs(TestUser.Joel).GetAsync($"api/projects/{feature.ProjectId}/work-items/by-key/{feature.FeatureKey}/demo");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<FeatureDemoDto>(text, Wire)!;
    }

    private async Task<T> StatesAsync<T>(Func<IFeatureDemoStates, Task<T>> read, Guid? userId = null)
    {
        Host.ActAs(userId ?? SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<IFeatureDemoStates>());
    }

    private static async Task ReopenAsync(NpgsqlConnection database, Guid featureId)
        => await database.ExecuteAsync(
            """
            UPDATE work_item w SET state_changed_at = now(), state_id = (
                SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = 'feature' AND s.category = 'inProgress' ORDER BY s.sort_order LIMIT 1)
            WHERE w.id = @featureId
            """,
            new { featureId });

    private static async Task SprintsOnAsync(NpgsqlConnection database, Guid projectId)
        => await database.ExecuteAsync("UPDATE project SET sprints_enabled = true WHERE id = @projectId", new { projectId });

    private static async Task RequestedAtAsync(NpgsqlConnection database, Guid featureId, DateTimeOffset at)
        => await database.ExecuteAsync("UPDATE feature_demo SET requested_at = @at WHERE feature_id = @featureId", new { featureId, at });

    private static async Task SayAsync(NpgsqlConnection database, Guid itemId, string body)
        => await database.ExecuteAsync(
            """
            INSERT INTO agent_activity (id, session_id, type, body, created_at)
            SELECT @id, s.id, 'response', @body, now() FROM agent_session s WHERE s.work_item_id = @itemId
            """,
            new { id = Guid.CreateVersion7(), itemId, body });

    private static async Task WorkAgainAsync(NpgsqlConnection database, Guid itemId)
    {
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(database);
        await new AgentSessionSeeds(itemId, connectionId).WithState("working").InsertAsync(database);
    }

    private sealed record Band(FeatureDemoStatus Status, string Headline, string Detail, bool CanCreate, string Label, string? Blocked);

    private const string NotFinishedWords = "Finish this Feature to make its demo.";
    private const string LiveWords = "An agent session is already making this demo.";
    private const string NoAgentWords = "This project has no agent connection. Choose one in the project's General settings.";

    private static readonly IReadOnlyDictionary<string, Band> MockUp = new Dictionary<string, Band>
    {
        ["A1"] = new(FeatureDemoStatus.NotFinished, NotFinishedWords, "A demo is a short video of what the Feature changed.", false, "Create demo", NotFinishedWords),
        ["A2"] = new(FeatureDemoStatus.None, "Make a demo of Guest checkout.",
            "An agent starts a copy of the project with sample data, films what this Feature changed and uploads the video here.", true, "Create demo", null),
        ["A3"] = new(FeatureDemoStatus.Blocked, "Waiting for this Feature's retro analysis.", "Ask an agent to run it. The demo starts by itself when the analysis is saved.",
            false, "Create demo", null),
        ["A4"] = new(FeatureDemoStatus.Working, "An agent is making the demo.", "Requested 22 Oct 2020 at 09:52 by Joel Dickson", false, "Create demo", LiveWords),
        ["A5"] = new(FeatureDemoStatus.Failed, "The agent session ended without uploading a video.", "It said: “" + Said + "”", true, "Create demo again", null),
        ["A6"] = new(FeatureDemoStatus.Ready, "This demo is from before the Feature was reopened.", "Delivered 22 Oct 2020. Finish the Feature again to remake it.",
            false, "Remake demo", NotFinishedWords),
        ["A7"] = new(FeatureDemoStatus.None, "Make a demo of Guest checkout.", NoAgentWords, false, "Create demo", NoAgentWords),
        ["A8"] = new(FeatureDemoStatus.Working, "An agent is making the demo.", "Requested just now by Joel Dickson", false, "Remake demo", LiveWords),
    };

    [TestCase("A1")]
    [TestCase("A2")]
    [TestCase("A3")]
    [TestCase("A4")]
    [TestCase("A5")]
    [TestCase("A6")]
    [TestCase("A7")]
    [TestCase("A8")]
    public async Task Status_WhenEachBandState_ShouldMatchTheMockUp(string band)
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, agent: band != "A7");
        switch (band)
        {
            case "A1":
                await ReopenAsync(database, feature.FeatureId);
                break;
            case "A3":
                await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
                break;
            case "A4":
                await FeatureDemoRows.WorkingAsync(database, feature);
                await RequestedAtAsync(database, feature.FeatureId, Asked);
                break;
            case "A5":
                var failed = await FeatureDemoRows.FailedAsync(database, feature);
                await SayAsync(database, failed.ItemId!.Value, Said);
                break;
            case "A6":
                await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
                await ReopenAsync(database, feature.FeatureId);
                break;
            case "A8":
                var old = await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
                await RequestedAtAsync(database, feature.FeatureId, TimeProvider.System.GetUtcNow());
                await WorkAgainAsync(database, old.ItemId!.Value);
                break;
        }

        var demo = await ReadAsync(feature);
        var read = await StatesAsync(states => states.StatusAsync(feature.FeatureId));

        var expected = MockUp[band];
        demo.Status.ShouldBe(expected.Status);
        read.ShouldBe(expected.Status);
        demo.Band.ShouldBe(new FeatureDemoBandDto(expected.Headline, expected.Detail));
        (demo.Actions.CanCreate, demo.Actions.CreateLabel, demo.Actions.CreateBlockedMessage).ShouldBe((expected.CanCreate, expected.Label, expected.Blocked));
        (demo.Video is not null).ShouldBe(band is "A6" or "A8");
    }

    [Test]
    public async Task Demo_WhenFeatureWasFinishedAgain_ShouldSayItIsFromBefore()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        await database.ExecuteAsync("UPDATE work_item SET state_changed_at = @at WHERE id = @id", new { at = Delivered.AddDays(1), id = feature.FeatureId });

        var demo = await ReadAsync(feature);

        (demo.Status, demo.FromBeforeReopen, demo.FinishedLabel).ShouldBe((FeatureDemoStatus.Ready, true, "23 Oct 2020"));
        demo.Band.ShouldBe(new FeatureDemoBandDto("This demo is from before the Feature was reopened.", "Delivered 22 Oct 2020 at 10:40"));
        (demo.Actions.CanCreate, demo.Actions.CreateLabel).ShouldBe((true, "Remake demo"));
    }

    [Test]
    public async Task Demo_WhenDelivered_ShouldCarryTheVideoChaptersAndScript()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var ready = await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        var files = (await database.QueryAsync<(string Name, string Ref)>("SELECT name, storage_ref FROM attachment WHERE work_item_id = @ItemId", new { ready.ItemId }))
            .ToDictionary(f => f.Name, f => f.Ref);
        var chapters = """{"durationSeconds":252,"chapters":[{"title":"Introduction","startSeconds":0},{"title":"Walkthrough","startSeconds":88}],"analytics":"unreachable"}""";
        await PutAsync(blobs, files["feature-demo-chapters.json"], chapters);
        await PutAsync(blobs, files["feature-demo-script.md"], "# Before and after");
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'failed', youtube_failure = 'No channel.' WHERE feature_id = @FeatureId", new { feature.FeatureId });

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Ready);
        demo.Band.ShouldBe(new FeatureDemoBandDto("The demo for Guest checkout is ready.", "Delivered 22 Oct 2020 at 10:40"));
        demo.Video.ShouldNotBeNull().DurationLabel.ShouldBe("4:12");
        demo.Chapters.Select(c => (c.Title, c.StartLabel)).ShouldBe([("Introduction", "0:00"), ("Walkthrough", "1:28")]);
        demo.ScriptHtml.ShouldNotBeNull().ShouldContain("Before and after");
        demo.AnalyticsWarning.ShouldNotBeNull();
        (demo.YouTube.FailureMessage, demo.Actions.CanRetryYouTube).ShouldBe(("No channel.", true));
        demo.Run.ShouldNotBeNull().ItemTitle.ShouldBe("Guest checkout demo");
        (demo.FromBeforeReopen, demo.Show, demo.Actions.CreateLabel).ShouldBe((false, true, "Remake demo"));
    }

    private static async Task PutAsync(IBlobStore blobs, string key, string text)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(text));
        await blobs.PutAsync(key, content, "text/plain", CancellationToken.None);
    }

    [Test]
    public async Task Status_WhenARemakeFailed_ShouldSayFailedAndKeepTheOldVideo()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var ready = await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        var failed = await FeatureDemoRows.FailedAsync(database, ready);
        await SayAsync(database, failed.ItemId!.Value, Said);

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Failed);
        demo.Video.ShouldNotBeNull().DeliveredLabel.ShouldBe("Delivered 22 Oct 2020 at 10:40");
        demo.AgentSaid.ShouldBe(new SprintDemoAgentSaidDto("The agent session ended without uploading a video.", Said));
        (demo.Actions.CanCreate, demo.Actions.CreateLabel).ShouldBe((true, "Create demo again"));
    }

    [Test]
    public async Task Demo_WhenSprintsAreBackOn_ShouldStillPlayAndRefuseANewOne()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var bare = await FeatureDemoRows.FinishedFeatureAsync(database, feature.ProjectId);
        await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        await SprintsOnAsync(database, feature.ProjectId);

        var demo = await ReadAsync(feature);
        var without = await ReadAsync(bare);

        (demo.Status, demo.Show, demo.Video is not null).ShouldBe((FeatureDemoStatus.Ready, true, true));
        (demo.Actions.CanCreate, demo.Actions.CreateBlockedMessage).ShouldBe((false, "This project plans in sprints. Make a demo from a closed sprint."));
        without.Show.ShouldBeFalse();
    }

    [Test]
    public async Task Demo_WhenSprintsAreOnAndARemakeWaits_ShouldNotShowTheWaitingText()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
        await SprintsOnAsync(database, feature.ProjectId);

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Ready);
        demo.Band.Headline.ShouldBe("The demo for Guest checkout is ready.");
        (await StatesAsync(states => states.StatusAsync(feature.FeatureId))).ShouldBe(FeatureDemoStatus.Ready);
    }

    [Test]
    public async Task Demo_WhenReopenedWhileWaiting_ShouldSayNotFinished()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
        await ReopenAsync(database, feature.FeatureId);

        var demo = await ReadAsync(feature);

        (demo.Status, demo.Band.Headline).ShouldBe((FeatureDemoStatus.NotFinished, "Finish this Feature to make its demo."));
        (demo.FinishedLabel, demo.BuiltInLabel).ShouldBe((null, null));
    }

    // The analysis is there but the demo still waits: the start was lost, so the button works again.
    [Test]
    public async Task Demo_WhenTheWaitingStartWasLost_ShouldOfferCreate()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
        await database.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, feature_id, created_by_user_id, agent_name, embedding_model, report_markdown)
            VALUES (@id, @ProjectId, 'feature', @FeatureId, @userId, 'Test agent', 'test-model', 'Test analysis.')
            """,
            new { id = Guid.NewGuid(), feature.ProjectId, feature.FeatureId, userId = SeedIds.Users.Joel });

        var demo = await ReadAsync(feature);

        (demo.Status, demo.Actions.CanCreate, demo.Actions.CreateLabel).ShouldBe((FeatureDemoStatus.Blocked, true, "Create demo"));
    }

    [Test]
    public async Task Demo_WhenTheRequestWasRefused_ShouldSayWhyAndOfferCreate()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
        await FeatureDemoRows.BlockedAsync(database, feature, FeatureDemoGate.RequesterLeftMessage);

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Blocked);
        demo.Band.ShouldBe(new FeatureDemoBandDto("The person who asked for this demo is no longer in the project.", "Press Create demo to ask again."));
        (demo.Actions.CanCreate, demo.Actions.CreateLabel).ShouldBe((true, "Create demo"));
    }

    [Test]
    public async Task Demo_WhenBaseUrlIsMissing_ShouldNotOfferCreate()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = ''");

        var demo = await ReadAsync(feature);

        (demo.Actions.CanCreate, demo.Actions.CreateBlockedMessage)
            .ShouldBe((false, "The instance has no base URL, so the demo's upload link cannot be made. Set it in the instance settings."));
        demo.Band.Detail.ShouldBe(demo.Actions.CreateBlockedMessage);
    }

    [Test]
    public async Task Demo_WhenAFeatureIsUnderIt_ShouldCoverItsStories()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        async Task<Guid> AddAsync(string type, Guid parent, string title, string order, string state = "completed")
        {
            var stateId = await database.QuerySingleAsync<Guid>(
                "SELECT id FROM state WHERE project_id = @ProjectId AND type = @type AND category = @state ORDER BY sort_order LIMIT 1",
                new { feature.ProjectId, type, state });
            return await new WorkItemBuilder(feature.ProjectId).WithType(type).WithParent(parent).WithTitle(title).WithBacklogOrder(order).WithState(stateId)
                .InsertAsync(database);
        }

        var second = await AddAsync("feature", feature.FeatureId, "Second under", "a2", "proposed");
        var first = await AddAsync("feature", feature.FeatureId, "First under", "a1");
        var removed = await AddAsync("feature", feature.FeatureId, "Removed under", "a0", "removed");
        await AddAsync("story", second, "In second", "b1", "proposed");
        await AddAsync("bug", first, "Bug in first", "b3");
        await AddAsync("story", first, "Story in first", "b2");
        await AddAsync("story", feature.FeatureId, "Own story", "b4");
        await AddAsync("story", removed, "Under a removed Feature", "b5");
        await AddAsync("story", feature.FeatureId, "Removed story", "b6", "removed");

        var demo = await ReadAsync(feature);

        demo.Covered.Select(c => c.Title).ShouldBe(
            ["Own story", "Under a removed Feature", "First under", "Story in first", "Bug in first", "Second under", "In second"],
            ignoreOrder: false);
        demo.Covered.Select(c => c.Type).Count(type => type == WorkItemTypeId.Feature).ShouldBe(2);
        demo.Covered.Where(c => c.Title is "First under" or "Story in first").Select(c => c.FeatureKey).Distinct().ShouldHaveSingleItem();
        demo.Covered.Single(c => c.Title == "Under a removed Feature").FeatureKey.ShouldBe(feature.FeatureKey);
        (demo.Closed, demo.Total).ShouldBe((4, 5));
    }

    // The last case is SW-1392's: 2 hours of work, closed a week later. Mutation: take the timeline's gap to the finish.
    [TestCase(-16, null, null)]
    [TestCase(-16, 16 * 24, "16 days")]
    [TestCase(2, null, null)]
    [TestCase(-7, 2, "2 h")]
    public async Task Demo_WhenFinished_ShouldSayHowLongItTookWhenTheEndOfTheWorkIsKnown(int startedAfterDays, int? resolvedAfterHours, string? expected)
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var story = await new WorkItemBuilder(feature.ProjectId).WithType("story").WithParent(feature.FeatureId).InsertAsync(database);
        var task = await new WorkItemBuilder(feature.ProjectId).WithType("task").WithParent(story).InsertAsync(database);
        var unstarted = await ReadAsync(feature);
        async Task MoveAsync(Guid item, string type, string category, int revision, DateTimeOffset at)
        {
            var state = await database.QuerySingleAsync<Guid>(
                "SELECT id FROM state WHERE project_id = @ProjectId AND type = @type AND category = @category ORDER BY sort_order LIMIT 1",
                new { feature.ProjectId, type, category });
            await new RevisionBuilder(item).WithRev(revision).WithChangedAt(at).WithChanges($$"""[{"field":"state","from":null,"to":"{{state}}"}]""").InsertAsync(database);
        }

        await MoveAsync(feature.FeatureId, "feature", "completed", 2, Finished);
        await MoveAsync(task, "task", "inProgress", 2, Finished.AddDays(startedAfterDays));
        if (resolvedAfterHours is { } hours)
        {
            await MoveAsync(task, "task", "resolved", 3, Finished.AddDays(startedAfterDays).AddHours(hours));
        }

        var demo = await ReadAsync(feature);

        (unstarted.FinishedLabel, unstarted.BuiltInLabel).ShouldBe(("21 Oct 2020", null));
        demo.BuiltInLabel.ShouldBe(expected);
    }

    [Test]
    public async Task Demo_WhenAskedAndStarted_ShouldSayRequestedAndByWhom()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.RequestedAsync(database, feature, requestedAt: TimeProvider.System.GetUtcNow());

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Requested);
        demo.Band.ShouldBe(new FeatureDemoBandDto("The demo is requested.", "Requested just now by Joel Dickson"));
        demo.Run.ShouldNotBeNull().RequestedLabel.ShouldBe("Requested just now");
    }

    [Test]
    public async Task Status_WhenReopenedWhileAnAgentWorks_ShouldSayWorking()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await FeatureDemoRows.WorkingAsync(database, feature);
        await ReopenAsync(database, feature.FeatureId);

        var demo = await ReadAsync(feature);

        demo.Status.ShouldBe(FeatureDemoStatus.Working);
        demo.Actions.CanCreate.ShouldBeFalse();
    }

    // Past the chapter limit a Feature has no chapter, but its stories are still covered under its own name.
    [Test]
    public async Task Demo_WhenMoreFeaturesThanChapters_ShouldStillCoverEveryStory()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var last = Guid.Empty;
        for (var i = 0; i < FeatureDemoCoverage.MaxFeatures; i++)
        {
            last = await new WorkItemBuilder(feature.ProjectId).WithType("feature").WithParent(feature.FeatureId).WithBacklogOrder($"a{i:00}").InsertAsync(database);
        }

        await new WorkItemBuilder(feature.ProjectId).WithType("story").WithParent(last).WithTitle("In the last one").InsertAsync(database);
        var lastKey = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @last", new { last });

        var demo = await ReadAsync(feature);

        demo.Covered.Count.ShouldBe(FeatureDemoCoverage.MaxFeatures + 1);
        (demo.Covered[^1].Title, demo.Covered[^1].FeatureKey).ShouldBe(("In the last one", lastKey));
    }

    [Test]
    public async Task Demo_WhenNotAMember_ShouldAnswerAsForAnUnknownFeature()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);

        var other = await Should.ThrowAsync<ApiException>(() => StatesAsync(states => states.StatusAsync(feature.FeatureId), SeedIds.Users.Priya));
        var unknown = await Should.ThrowAsync<ApiException>(() => StatesAsync(states => states.StatusAsync(Guid.NewGuid()), SeedIds.Users.Priya));
        var list = await Should.ThrowAsync<ApiException>(
            () => StatesAsync(states => states.FinishedAsync(feature.ProjectId, false, 10), SeedIds.Users.Priya));

        (other.Code, other.Message).ShouldBe((unknown.Code, unknown.Message));
        list.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task FinishedList_WhenAskedForThoseWithoutADemo_ShouldLeaveOutTheRest()
    {
        await using var database = await OpenDatabaseAsync();
        var older = await ArrangeAsync(database);
        var withVideo = await FeatureDemoRows.FinishedFeatureAsync(database, older.ProjectId, "Has a video", Finished.AddDays(2));
        await FeatureDemoRows.ReadyAsync(database, withVideo, Delivered.AddDays(2));
        var failed = await FeatureDemoRows.FinishedFeatureAsync(database, older.ProjectId, "Failed", Finished.AddDays(1));
        await FeatureDemoRows.FailedAsync(database, failed);
        var reopened = await FeatureDemoRows.FinishedFeatureAsync(database, older.ProjectId, "Reopened");
        await ReopenAsync(database, reopened.FeatureId);

        var all = await StatesAsync(states => states.FinishedAsync(older.ProjectId, false, 2));
        var without = await StatesAsync(states => states.FinishedAsync(older.ProjectId, true, 10));

        all.Total.ShouldBe(3);
        all.Rows.ShouldBe(
        [
            new FeatureDemoListRowDto(
                withVideo.FeatureKey, "Has a video", Finished.AddDays(2), FeatureDemoStatus.Ready, false, "4:12",
                $"/p/{withVideo.FeatureKey.Split('-')[0]}/items/{withVideo.FeatureKey}/demo"),
            new FeatureDemoListRowDto(
                failed.FeatureKey, "Failed", Finished.AddDays(1), FeatureDemoStatus.Failed, false, null,
                $"/p/{failed.FeatureKey.Split('-')[0]}/items/{failed.FeatureKey}/demo"),
        ]);
        without.Total.ShouldBe(2);
        without.Rows.Select(r => r.Key).ShouldBe([failed.FeatureKey, older.FeatureKey]);
    }

    [TestCase("waiting", FeatureDemoStatus.Blocked, true)]
    [TestCase("waiting behind an older video", FeatureDemoStatus.Ready, true)]
    [TestCase("could not start", FeatureDemoStatus.Blocked, false)]
    [TestCase("waiting with sprints back on", FeatureDemoStatus.Blocked, false)]
    public async Task FinishedList_WhenADemoIsHeld_ShouldSayWhetherItWaitsForTheAnalysis(string held, FeatureDemoStatus status, bool waits)
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        switch (held)
        {
            case "waiting":
                await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
                break;
            case "waiting behind an older video":
                var old = await FeatureDemoRows.ReadyAsync(database, feature, Delivered);
                await FeatureDemoRows.WaitingAsync(database, old, FeatureDemoGate.WaitingMessage);
                // What a delivery through the older link leaves behind: the video is newer than the request, and the request still waits.
                await database.ExecuteAsync(
                    "UPDATE feature_demo SET delivered_at = @at, blocked_message = NULL WHERE feature_id = @FeatureId",
                    new { at = TimeProvider.System.GetUtcNow(), feature.FeatureId });
                break;
            case "could not start":
                await FeatureDemoRows.BlockedAsync(database, feature, FeatureDemoGate.FailedMessage);
                break;
            case "waiting with sprints back on":
                await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);
                await database.ExecuteAsync("UPDATE project SET sprints_enabled = true WHERE id = @ProjectId", new { feature.ProjectId });
                break;
        }

        var list = await StatesAsync(states => states.FinishedAsync(feature.ProjectId, false, 10));

        var row = list.Rows.ShouldHaveSingleItem();
        (row.Status, row.WaitsForAnalysis).ShouldBe((status, waits));
    }
}
