using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros.Analysis;

// The delays of export_retro_points and record_retro_analysis, with doubles for the delay rule, the questions and the demo gate.
// Each test arranges its own sprint and Features, and names its causes after them, so none reaches another.
[TestFixture]
public class RetroAnalysisDelayTests : McpFixture
{
    private static readonly DateTimeOffset Now = new(2027, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FoundDelays _delays = new();
    private readonly AskedQuestions _questions = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.RemoveAll<IFeatureDelays>();
        services.AddSingleton<IFeatureDelays>(_delays);
        services.RemoveAll<IDelayQuestions>();
        services.AddSingleton<IDelayQuestions>(_questions);
        services.RemoveAll<ISprintDemoGate>();
        services.AddSingleton<ReleasedDemos>();
        services.AddSingleton<ISprintDemoGate>(sp => sp.GetRequiredService<ReleasedDemos>());
    };

    private ReleasedDemos Demos => Host.Services.GetRequiredService<ReleasedDemos>();

    [Test]
    public async Task Export_WhenTheSprintHasADelay_ShouldCarryItOnTheFirstPageOnly()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge));
        await PointsAsync(sprint, 2);

        var first = await ExportAsync($$"""{"project":"SHIP","sprint":"{{sprint.Name}}","limit":1}""");
        var second = await ExportAsync($$"""{"project":"SHIP","sprint":"{{sprint.Name}}","limit":1,"cursor":"{{first.GetProperty("next_cursor").GetString()}}"}""");

        var delay = first.GetProperty("delays").EnumerateArray().ShouldHaveSingleItem();
        delay.GetProperty("feature").GetString().ShouldBe(feature.Key);
        delay.GetProperty("title").GetString().ShouldBe(feature.Title);
        delay.GetProperty("kind").GetString().ShouldBe("waitingForMerge");
        delay.GetProperty("hours").GetDouble().ShouldBe(10.7);
        delay.GetProperty("label").GetString().ShouldBe("10.7 h");
        delay.GetProperty("share_of_build").GetDouble().ShouldBe(0.43);
        var waits = delay.GetProperty("waits");
        waits[0].GetProperty("pull_request").GetString().ShouldBe("https://example.com/pull/1");
        waits[0].GetProperty("items")[0].GetString().ShouldBe("SHIP-2");
        waits[0].GetProperty("hours").GetDouble().ShouldBe(6.1);
        waits[1].GetProperty("pull_request").ValueKind.ShouldBe(JsonValueKind.Null);
        second.GetProperty("points").GetArrayLength().ShouldBe(1);
        second.GetProperty("delays").GetArrayLength().ShouldBe(0);
        second.GetProperty("previous_causes").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Export_WhenTheScopeIsAFeature_ShouldCarryItsDelays()
    {
        var feature = await FeatureAsync();
        _delays.Set(feature.Id, Delay(feature, FeatureDelayKind.Blocked));

        var result = await ExportAsync($$"""{"project":"SHIP","feature":"{{feature.Key}}"}""");

        result.GetProperty("delays").EnumerateArray().ShouldHaveSingleItem().GetProperty("kind").GetString().ShouldBe("blocked");
    }

    [Test]
    public async Task Export_WhenTheScopeIsARange_ShouldHaveNoDelays()
    {
        await CauseAsync(await FeatureAsync(), "range-cause", Now.AddDays(-1));

        var result = await ExportAsync("""{"project":"SHIP","from":"2001-01-01","to":"2001-01-02"}""");

        result.GetProperty("delays").GetArrayLength().ShouldBe(0);
        result.GetProperty("previous_causes").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Export_WhenACauseWasFoundBefore_ShouldListItWithItsAction()
    {
        var feature = await FeatureAsync();
        var action = await ActionAsync();
        var older = Slug("older", feature);
        var newer = Slug("newer", feature);
        await CauseAsync(feature, older, Now.AddDays(-3), action.Id);
        await CauseAsync(feature, newer, Now.AddDays(-2));

        var result = await ExportAsync($$"""{"project":"SHIP","feature":"{{feature.Key}}"}""");

        var causes = result.GetProperty("previous_causes").EnumerateArray().Where(cause => cause.GetProperty("feature").GetString() == feature.Key).ToList();
        causes.Select(cause => cause.GetProperty("cause_ref").GetString()).ShouldBe([newer, older]);
        causes[0].GetProperty("action").ValueKind.ShouldBe(JsonValueKind.Null);
        causes[1].GetProperty("action").GetString().ShouldBe(action.Key);
        causes[1].GetProperty("cause").GetString().ShouldBe("Nobody was asked to merge.");
    }

    [Test]
    public async Task Export_WhenTheActionIsInAProjectIAmNotIn_ShouldNotNameIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var theirs = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Priya, ProjectRole.Member));
        var action = await new WorkItemBuilder(theirs.Id).WithType("action").InsertAsync(connection);
        var feature = await FeatureAsync();
        await CauseAsync(feature, Slug("theirs", feature), Now.AddDays(-1), action);

        var result = await ExportAsync($$"""{"project":"SHIP","feature":"{{feature.Key}}"}""");

        var cause = result.GetProperty("previous_causes").EnumerateArray().Single(found => found.GetProperty("feature").GetString() == feature.Key);
        cause.GetProperty("action").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Export_WhenTheActionIsRemoved_ShouldNotNameIt()
    {
        var feature = await FeatureAsync();
        await using var connection = await OpenDatabaseAsync();
        var action = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("action").WithStateNamed("Removed").InsertAsync(connection);
        await CauseAsync(feature, Slug("removed", feature), Now.AddDays(-1), action);

        var result = await ExportAsync($$"""{"project":"SHIP","feature":"{{feature.Key}}"}""");

        var cause = result.GetProperty("previous_causes").EnumerateArray().Single(found => found.GetProperty("feature").GetString() == feature.Key);
        cause.GetProperty("action").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Preview_WhenADelayIsLeftOut_ShouldNameIt()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge), Delay(feature, FeatureDelayKind.BetweenTasks));

        var reply = await PreviewAsync(sprint, Unexplained(feature, "waitingForMerge"));

        Error(reply).ShouldBe(("validation", "delays"));
        Message(reply).ShouldContain($"{feature.Key} betweenTasks");
    }

    [Test]
    public async Task Preview_WhenADelayIsNotThere_ShouldNameIt()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge));

        var reply = await PreviewAsync(sprint, Unexplained(feature, "waitingForMerge"), Unexplained(feature, "blocked"));

        Error(reply).ShouldBe(("validation", "delays[1]"));
        Message(reply).ShouldContain($"{feature.Key} blocked");
    }

    [Test]
    public async Task Preview_WhenACauseHasNoEvidence_ShouldNameTheField()
    {
        var sprint = await SprintAsync();
        var first = await FeatureAsync();
        var second = await FeatureAsync();

        var reply = await PreviewAsync(sprint, Unexplained(first, "blocked"), new { feature = second.Key, kind = "blocked", cause_ref = "a", cause = "b", proposed_change = "d" });

        Error(reply).ShouldBe(("validation", "delays[1].evidence"));
    }

    [TestCase("cause_ref")]
    [TestCase("cause")]
    [TestCase("proposed_change")]
    public async Task Preview_WhenACauseLacksAnotherPart_ShouldNameTheField(string missing)
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        var delay = new Dictionary<string, string>
        {
            ["feature"] = feature.Key, ["kind"] = "blocked", ["cause_ref"] = "a", ["cause"] = "b", ["evidence"] = "c", ["proposed_change"] = "d",
        };
        delay.Remove(missing);

        var reply = await PreviewAsync(sprint, delay);

        Error(reply).ShouldBe(("validation", $"delays[0].{missing}"));
    }

    [Test]
    public async Task Preview_WhenADelayIsSentTwice_ShouldRefuse()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));

        var reply = await PreviewAsync(sprint, Unexplained(feature, "blocked"), Unexplained(feature, "blocked"));

        Error(reply).ShouldBe(("validation", "delays[1].kind"));
    }

    [Test]
    public async Task Preview_WhenADateRangeHasDelays_ShouldRefuse()
    {
        var feature = await FeatureAsync();

        var reply = await CallToolAsync(
            await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis",
            Arguments(new { from = "2001-01-01", to = "2001-01-02" }, [Unexplained(feature, "blocked")], null));

        Error(reply).ShouldBe(("validation", "delays"));
    }

    [Test]
    public async Task Preview_WhenACauseRepeatsWithoutAnAction_ShouldRefuse()
    {
        var sprint = await SprintAsync();
        var first = await FeatureAsync();
        var second = await FeatureAsync();
        var action = await ActionAsync();
        _delays.Set(sprint.Id, Delay(first, FeatureDelayKind.Blocked), Delay(second, FeatureDelayKind.Blocked));
        var causeRef = Slug("twice", first);

        var reply = await PreviewAsync(sprint, Explained(first, "blocked", causeRef, action.Key), Explained(second, "blocked", causeRef));

        Error(reply).ShouldBe(("validation", "delays[1].action"));
        Message(reply).ShouldContain("capture_work");
        Message(reply).ShouldContain("if it is in the project that gets the action items");
    }

    [Test]
    public async Task Preview_WhenACauseWasFoundEarlier_ShouldNeedAnAction()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        var action = await ActionAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));
        var causeRef = Slug("again", feature);
        await CauseAsync(await FeatureAsync(), causeRef, Now.AddDays(-5));

        var without = await PreviewAsync(sprint, Explained(feature, "blocked", causeRef));
        var with = await PreviewAsync(sprint, Explained(feature, "blocked", causeRef, action.Key));

        Error(without).ShouldBe(("validation", "delays[0].action"));
        with.IsToolError().ShouldBeFalse(with.Body);
    }

    [Test]
    public async Task Preview_WhenTheSameSprintIsAnalysedAgain_ShouldNotNeedAnAction()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));
        await ApplyAsync(new { sprint = sprint.Name }, Explained(feature, "blocked", Slug("rerun", feature)));

        var reply = await PreviewAsync(sprint, Explained(feature, "blocked", Slug("rerun", feature)));

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }

    [Test]
    public async Task Preview_WhenTheFeatureWasAnalysedBeforeItsSprint_ShouldNotNeedAnAction()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(feature.Id, Delay(feature, FeatureDelayKind.Blocked));
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));
        await ApplyAsync(new { feature = feature.Key }, Explained(feature, "blocked", Slug("first", feature)));

        var reply = await PreviewAsync(sprint, Explained(feature, "blocked", Slug("first", feature)));

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }

    [Test]
    public async Task Preview_WhenTheFeatureHadTheCauseForAnotherKind_ShouldNeedAnAction()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge));
        await CauseAsync(feature, Slug("kind", feature), Now.AddDays(-5));

        var reply = await PreviewAsync(sprint, Explained(feature, "waitingForMerge", Slug("kind", feature)));

        Error(reply).ShouldBe(("validation", "delays[0].action"));
    }

    [Test]
    public async Task Preview_WhenTwoCauseRefsDifferOnlyInCase_ShouldCountThemAsOne()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked), Delay(feature, FeatureDelayKind.BetweenTasks));

        var reply = await PreviewAsync(sprint, Explained(feature, "blocked", "Slow-Review"), Explained(feature, "betweenTasks", " slow-review "));

        Error(reply).ShouldBe(("validation", "delays[0].action"));
    }

    [TestCase("slow review")]
    [TestCase("slow_review")]
    public async Task Preview_WhenTheCauseRefIsNotASlug_ShouldNameIt(string causeRef)
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));

        var reply = await PreviewAsync(sprint, Explained(feature, "blocked", causeRef));

        Error(reply).ShouldBe(("validation", "delays[0].cause_ref"));
        Message(reply).ShouldContain("letters, digits and hyphens");
    }

    [Test]
    public async Task Preview_WhenTheActionIsNotAnActionItem_ShouldRefuse()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));

        var reply = await PreviewAsync(sprint, Explained(feature, "blocked", Slug("wrong", feature), feature.Key));

        Error(reply).ShouldBe(("validation", "delays[0].action"));
    }

    [Test]
    public async Task Preview_WhenADelayIsUnexplained_ShouldSayWhoWouldBeAskedAndAskNobody()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));

        var reply = await PreviewAsync(sprint, Unexplained(feature, "blocked"));

        reply.ResultText().ShouldContain("Questions about unexplained delays: 1, to the person who closed the sprint");
        reply.Structured().GetProperty("delays").GetProperty("unexplained").GetInt32().ShouldBe(1);
        reply.Structured().GetProperty("questions_item").ValueKind.ShouldBe(JsonValueKind.Null);
        _questions.For(sprint.Id).ShouldBeEmpty();
    }

    [Test]
    public async Task Apply_WhenADelayIsExplained_ShouldStoreTheServersHours()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        var action = await ActionAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge));

        var applied = await ApplyAsync(new { sprint = sprint.Name }, Explained(feature, "waitingForMerge", Slug("once", feature), action.Key));

        var row = (await StoredAsync(applied)).ShouldHaveSingleItem();
        row.ShouldBe(new StoredDelay(
            feature.Id, "waitingForMerge", 10.7, 0.43, "10.7 h", Slug("once", feature), "Nobody was asked to merge.", "The pull request.", "Ask on opening.", action.Id, null));
        var counts = applied.GetProperty("delays");
        (counts.GetProperty("total").GetInt32(), counts.GetProperty("explained").GetInt32(), counts.GetProperty("unexplained").GetInt32()).ShouldBe((1, 1, 0));
    }

    [Test]
    public async Task Apply_WhenADelayIsUnexplained_ShouldStoreItsQuestion()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge), Delay(feature, FeatureDelayKind.Blocked));

        var applied = await ApplyAsync(
            new { sprint = sprint.Name }, Explained(feature, "waitingForMerge", Slug("one", feature)), Unexplained(feature, "blocked"));

        var call = _questions.For(sprint.Id).ShouldHaveSingleItem();
        call.Owner.ShouldBe(SeedIds.Users.Joel);
        call.Delays.ShouldHaveSingleItem().Kind.ShouldBe(FeatureDelayKind.Blocked);
        var rows = await StoredAsync(applied);
        rows.Single(row => row.Kind == "blocked").QuestionId.ShouldBe(call.QuestionIds.ShouldHaveSingleItem());
        rows.Single(row => row.Kind == "blocked").Cause.ShouldBeNull();
        rows.Single(row => row.Kind == "waitingForMerge").QuestionId.ShouldBeNull();
        applied.GetProperty("questions_item").GetString().ShouldBe(AskedQuestions.ItemKey);
    }

    [Test]
    public async Task Apply_WhenAskingFails_ShouldStoreTheAnalysisAndWarn()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.Blocked));
        _questions.Fail(sprint.Id);

        var applied = await ApplyAsync(new { sprint = sprint.Name }, Unexplained(feature, "blocked"));

        (await StoredAsync(applied)).ShouldHaveSingleItem().QuestionId.ShouldBeNull();
        applied.GetProperty("questions_item").ValueKind.ShouldBe(JsonValueKind.Null);
        applied.GetProperty("warnings").EnumerateArray().Select(warning => warning.GetString()).ShouldContain("The questions about the unexplained delays could not be asked.");
    }

    [Test]
    public async Task Apply_WhenTheDelaysChangedSinceThePreview_ShouldWarnAndStoreTheOnesThatMatch()
    {
        var sprint = await SprintAsync();
        var feature = await FeatureAsync();
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge), Delay(feature, FeatureDelayKind.Blocked));
        var scope = new { sprint = sprint.Name };
        object[] delays = [Unexplained(feature, "waitingForMerge"), Unexplained(feature, "blocked")];
        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var preview = await CallToolAsync(token, "record_retro_analysis", Arguments(scope, delays, null));
        _delays.Set(sprint.Id, Delay(feature, FeatureDelayKind.WaitingForMerge), Delay(feature, FeatureDelayKind.BetweenTasks));

        var reply = await CallToolAsync(token, "record_retro_analysis", Arguments(scope, delays, preview.Structured().GetProperty("plan").GetString()));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        (await StoredAsync(reply.Structured())).ShouldHaveSingleItem().Kind.ShouldBe("waitingForMerge");
        var warnings = reply.Structured().GetProperty("warnings").EnumerateArray().Select(warning => warning.GetString()!).ToList();
        warnings.ShouldContain(warning => warning.Contains($"{feature.Key} blocked is no longer there", StringComparison.Ordinal));
        warnings.ShouldContain(warning => warning.Contains($"{feature.Key} betweenTasks is new", StringComparison.Ordinal));
    }

    [Test]
    public async Task Apply_WhenTheSprintHasNoPoints_ShouldSaveAndReleaseTheDemo()
    {
        var sprint = await SprintAsync();

        var applied = await ApplyAsync(new { sprint = sprint.Name });

        applied.GetProperty("analysis_id").GetString().ShouldNotBeNullOrEmpty();
        applied.GetProperty("delays").GetProperty("total").GetInt32().ShouldBe(0);
        Demos.For(sprint.Id).ShouldBe([(SeedIds.Projects.Ship, 1)]);
    }

    [Test]
    public async Task Apply_WhenTheScopeIsAFeature_ShouldNotReleaseADemo()
    {
        var feature = await FeatureAsync();
        _delays.Set(feature.Id, Delay(feature, FeatureDelayKind.Blocked));
        var released = Demos.Count;
        var asked = _questions.Count;

        var applied = await ApplyAsync(new { feature = feature.Key }, Unexplained(feature, "blocked"));

        (await StoredAsync(applied)).ShouldHaveSingleItem().QuestionId.ShouldBeNull();
        Demos.Count.ShouldBe(released);
        _questions.Count.ShouldBe(asked);
    }

    [Test]
    public async Task Apply_ShouldWriteTheTimeOfTheAnalysisFromTheClock()
    {
        var sprint = await SprintAsync();

        var applied = await ApplyAsync(new { sprint = sprint.Name });

        await using var connection = await OpenDatabaseAsync();
        var createdAt = await connection.QuerySingleAsync<DateTime>(
            "SELECT created_at FROM retro_analysis WHERE id = @id", new { id = Guid.Parse(applied.GetProperty("analysis_id").GetString()!) });
        createdAt.ShouldBe(Now.UtcDateTime);
    }

    private static string Slug(string prefix, Feature feature) => $"{prefix}-{feature.Key}".ToLowerInvariant();

    private static FeatureDelay Delay(Feature feature, FeatureDelayKind kind)
        => new(
            feature.Id, feature.Key, feature.Title, kind, 10.7, "10.7 h", 0.43,
            [
                new FeatureDelayWait(Now.AddDays(-2), Now.AddDays(-2).AddHours(6.1), 6.1, "6.1 h", "https://example.com/pull/1", ["SHIP-2"]),
                new FeatureDelayWait(Now.AddDays(-1), Now.AddDays(-1).AddHours(4.6), 4.6, "4.6 h", null, []),
            ]);

    private static object Unexplained(Feature feature, string kind) => new { feature = feature.Key, kind };

    private static object Explained(Feature feature, string kind, string causeRef, string? action = null)
        => new
        {
            feature = feature.Key, kind, cause_ref = causeRef, cause = "Nobody was asked to merge.", evidence = "The pull request.", proposed_change = "Ask on opening.", action,
        };

    private static string Arguments(object scope, object[] delays, string? plan)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["project"] = "SHIP", ["embedding_model"] = "e5-test", ["report_markdown"] = "# Report", ["points"] = Array.Empty<object>(), ["delays"] = delays, ["plan"] = plan,
        };
        foreach (var property in scope.GetType().GetProperties())
        {
            arguments[property.Name] = property.GetValue(scope);
        }

        return JsonSerializer.Serialize(arguments);
    }

    private async Task<McpReply> PreviewAsync((Guid Id, string Name) sprint, params object[] delays)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(new { sprint = sprint.Name }, delays, null));

    private async Task<JsonElement> ApplyAsync(object scope, params object[] delays)
    {
        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var preview = await CallToolAsync(token, "record_retro_analysis", Arguments(scope, delays, null));
        preview.IsToolError().ShouldBeFalse(preview.Body);
        var reply = await CallToolAsync(token, "record_retro_analysis", Arguments(scope, delays, preview.Structured().GetProperty("plan").GetString()));
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private async Task<JsonElement> ExportAsync(string arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "export_retro_points", arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private static (string Code, string? Field) Error(McpReply reply)
    {
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    private static string Message(McpReply reply) => reply.Structured().GetProperty("error").GetProperty("message").GetString()!;

    private async Task<(Guid Id, string Name)> SprintAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var id = Guid.NewGuid();
        var name = string.Create(CultureInfo.InvariantCulture, $"Delays {id:N}");
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @project, @name, DATE '2001-01-01', DATE '2001-01-14')",
            new { id, project = SeedIds.Projects.Ship, name });
        return (id, name);
    }

    private async Task PointsAsync((Guid Id, string Name) sprint, int count)
    {
        await using var connection = await OpenDatabaseAsync();
        var seed = new RetroSeed(connection, SeedIds.Projects.Ship);
        var retro = await seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, SprintId: sprint.Id, AgentName: $"agent-{Guid.NewGuid():N}"));
        for (var index = 0; index < count; index++)
        {
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Point {index}", Position: index));
        }
    }

    private async Task<Feature> ItemAsync(string type, string title)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).WithTitle(title).InsertAsync(connection);
        return new Feature(id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }), title);
    }

    private Task<Feature> FeatureAsync() => ItemAsync("feature", "A slow Feature");

    private Task<Feature> ActionAsync() => ItemAsync("action", "Ask for the merge");

    // An earlier analysis of the project that gave one cause.
    private async Task CauseAsync(Feature feature, string causeRef, DateTimeOffset createdAt, Guid? action = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var analysis = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, feature_id, created_by_user_id, agent_name, embedding_model, report_markdown, created_at)
            VALUES (@analysis, @project, 'feature', @feature, @user, 'Test agent', 'test-model', 'Earlier.', @createdAt);
            INSERT INTO retro_analysis_delay (id, analysis_id, feature_id, kind, hours, share_of_build, label, cause_ref, cause, evidence, proposed_change, action_work_item_id)
            VALUES (@id, @analysis, @feature, 'blocked', 3, 0.3, '3 h', @causeRef, 'Nobody was asked to merge.', 'e', 'p', @action);
            """,
            new { analysis, id = Guid.NewGuid(), project = SeedIds.Projects.Ship, feature = feature.Id, user = SeedIds.Users.Joel, createdAt, causeRef, action });
    }

    private async Task<List<StoredDelay>> StoredAsync(JsonElement applied)
    {
        await using var connection = await OpenDatabaseAsync();
        var rows = await connection.QueryAsync<StoredDelay>(
            """
            SELECT feature_id AS FeatureId, kind, hours, share_of_build AS ShareOfBuild, label, cause_ref AS CauseRef, cause, evidence, proposed_change AS ProposedChange,
                   action_work_item_id AS ActionId, question_id AS QuestionId
            FROM retro_analysis_delay WHERE analysis_id = @analysis
            """,
            new { analysis = Guid.Parse(applied.GetProperty("analysis_id").GetString()!) });
        return [.. rows];
    }

    private sealed record Feature(Guid Id, string Key, string Title);

    private sealed record StoredDelay(
        Guid FeatureId, string Kind, double Hours, double ShareOfBuild, string Label, string? CauseRef, string? Cause, string? Evidence, string? ProposedChange, Guid? ActionId, Guid? QuestionId);

    // Keyed by the sprint or Feature a test arranged.
    private sealed class FoundDelays : IFeatureDelays
    {
        private readonly ConcurrentDictionary<Guid, FeatureDelay[]> _found = new();

        public void Set(Guid scope, params FeatureDelay[] delays) => _found[scope] = delays;

        public Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<FeatureDelays>>([.. featureIds.Select(id => new FeatureDelays(id, 25, 11, _found.GetValueOrDefault(id, [])))]);

        public Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<FeatureDelays>>(
                [.. _found.GetValueOrDefault(sprintId, []).GroupBy(delay => delay.FeatureId).Select(group => new FeatureDelays(group.Key, 25, 11, [.. group]))]);
    }

    private sealed class AskedQuestions : IDelayQuestions
    {
        public const string ItemKey = "SHIP-9999";

        private readonly ConcurrentQueue<Call> _calls = new();
        private readonly ConcurrentDictionary<Guid, bool> _failing = new();

        public int Count => _calls.Count;

        public void Fail(Guid sprintId) => _failing[sprintId] = true;

        public IReadOnlyList<Call> For(Guid sprintId) => [.. _calls.Where(call => call.SprintId == sprintId)];

        public Task<DelayQuestionsAsked?> AskAsync(
            Guid projectId, Guid sprintId, Guid fallbackOwner, IReadOnlyList<FeatureDelay> unexplained, CancellationToken cancellationToken)
        {
            if (_failing.ContainsKey(sprintId))
            {
                throw new InvalidOperationException("The questions cannot be written.");
            }

            var questions = unexplained.Select(delay => new DelayQuestion(delay.FeatureId, delay.Kind, Guid.NewGuid())).ToList();
            _calls.Enqueue(new Call(sprintId, fallbackOwner, unexplained, [.. questions.Select(question => question.QuestionId)]));
            return Task.FromResult(questions.Count == 0 ? null : new DelayQuestionsAsked(ItemKey, questions));
        }

        public sealed record Call(Guid SprintId, Guid Owner, IReadOnlyList<FeatureDelay> Delays, IReadOnlyList<Guid> QuestionIds);
    }

    // Records each release with the number of analyses of the sprint already committed when it came.
    private sealed class ReleasedDemos(NpgsqlDataSource dataSource) : ISprintDemoGate
    {
        private readonly ConcurrentQueue<(Guid Sprint, Guid Project, int Saved)> _released = new();

        public int Count => _released.Count;

        public IReadOnlyList<(Guid Project, int Saved)> For(Guid sprintId) => [.. _released.Where(call => call.Sprint == sprintId).Select(call => (call.Project, call.Saved))];

        public Task<bool> IsReadyAsync(Guid sprintId, CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task ReleaseAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            var saved = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT count(*)::int FROM retro_analysis WHERE sprint_id = @sprintId", new { sprintId }, cancellationToken: cancellationToken));
            _released.Enqueue((sprintId, projectId, saved));
        }
    }
}
