using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.Mcp.Work;

namespace ShipLean.WebApi.Tests.Mcp.Capture;

// create_feature and refine_work_item set a Feature's measure, get_work_item and get_brief show it, as Joel on SHIP.
[TestFixture]
public class MeasureToolTests : McpFixture
{
    private const string Measure = """{"what":"Checkouts finished in two taps","today":"0 a week","target":"50 a week","by":"30 Nov 2026","source":"the checkout dashboard"}""";
    private const string Line = "Checkouts finished in two taps · today 0 a week · target 50 a week · by 30 Nov 2026 · from the checkout dashboard";

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<StoreInterference>();
        WorkItemStoreDecoration.Decorate(services, (real, sp) => new InterferingWorkItemStore(real, sp.GetRequiredService<StoreInterference>()));
    };

    private StoreInterference Interference => Host.Services.GetRequiredService<StoreInterference>();

    [SetUp]
    public void ResetInterference() => Interference.Reset();

    [Test]
    public async Task CreateFeature_WhenMeasureGiven_ShouldShowItOnTheFeature()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var key = await CreateAsync(token, Measure);

        var measure = (await ItemAsync(token, key)).GetProperty("measure");
        measure.GetProperty("what").GetString().ShouldBe("Checkouts finished in two taps");
        measure.GetProperty("today").GetString().ShouldBe("0 a week");
        measure.GetProperty("target").GetString().ShouldBe("50 a week");
        measure.GetProperty("by").GetString().ShouldBe("30 Nov 2026");
        measure.GetProperty("source").GetString().ShouldBe("the checkout dashboard");
        measure.TryGetProperty("result", out _).ShouldBeFalse();
    }

    [Test]
    public async Task CreateFeature_WhenNoMeasure_ShouldLeaveItOut()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var key = await CreateAsync(token, null);

        (await ItemAsync(token, key)).TryGetProperty("measure", out _).ShouldBeFalse();
    }

    [Test]
    public async Task CreateFeature_WhenTargetIsPlaceholder_ShouldNameThePartAndCreateNothing()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        const string title = "Never created with a placeholder";

        var reply = await CallToolAsync(token, "create_feature", $$"""{"project":"SHIP","title":"{{title}}","goal":"Sell more.","measure":{{Measure.Replace("50 a week", "to confirm", StringComparison.Ordinal)}}}""");

        RefusedField(reply).ShouldBe("measure.target");
        await using var connection = await OpenDatabaseAsync();
        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM work_item WHERE title = @title", new { title })).ShouldBe(0);
    }

    [Test]
    public async Task Refine_WhenOnlyResultGiven_ShouldKeepTheOtherParts()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, Measure);

        var reply = await RefineAsync(token, key, """{"result":{"value":"62 a week","on":"2026-11-30","met":true}}""");

        reply.IsToolError().ShouldBeFalse();
        reply.Structured().GetProperty("changed").EnumerateArray().Select(c => c.GetString()).ShouldBe(["measure"]);
        var item = await ItemAsync(token, key);
        var measure = item.GetProperty("measure");
        measure.GetProperty("target").GetString().ShouldBe("50 a week");
        measure.GetProperty("result").GetProperty("value").GetString().ShouldBe("62 a week");
        measure.GetProperty("result").GetProperty("on").GetString().ShouldBe("2026-11-30");
        measure.GetProperty("result").GetProperty("met").GetBoolean().ShouldBeTrue();
        item.GetProperty("history")[0].GetProperty("changes")[0].GetProperty("to").GetString().ShouldBe(Line + " · result 62 a week on 2026-11-30, met");
    }

    [Test]
    public async Task Refine_WhenOnePartGiven_ShouldKeepTheRest()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, Measure);

        (await RefineAsync(token, key, """{"target":"80 a week"}""")).IsToolError().ShouldBeFalse();

        var measure = (await ItemAsync(token, key)).GetProperty("measure");
        measure.GetProperty("target").GetString().ShouldBe("80 a week");
        measure.GetProperty("what").GetString().ShouldBe("Checkouts finished in two taps");
    }

    [TestCase("")]
    [TestCase("  ")]
    public async Task Refine_WhenWhatIsEmpty_ShouldClearTheMeasure(string what)
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, Measure);

        (await RefineAsync(token, key, $$"""{"what":"{{what}}"}""")).IsToolError().ShouldBeFalse();

        (await ItemAsync(token, key)).TryGetProperty("measure", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Refine_WhenTargetIsPlaceholder_ShouldNameThePartAndKeepTheMeasure()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, Measure);

        var reply = await RefineAsync(token, key, """{"target":"6 a week (to confirm)"}""");

        RefusedField(reply).ShouldBe("measure.target");
        (await ItemAsync(token, key)).GetProperty("measure").GetProperty("target").GetString().ShouldBe("50 a week");
    }

    [Test]
    public async Task Refine_WhenResultOnFeatureWithoutMeasure_ShouldAskForTheMeasure()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, null);

        var reply = await RefineAsync(token, key, """{"result":{"value":"62 a week","on":"2026-11-30"}}""");

        RefusedField(reply).ShouldBe("measure.what");
    }

    [Test]
    public async Task Refine_WhenItemIsStory_ShouldReturnValidation()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var captured = await CallToolAsync(token, "capture_work", """{"project":"SHIP","items":[{"type":"story","title":"Not measured"}]}""");
        var key = captured.Structured().GetProperty("items")[0].GetProperty("key").GetString()!;

        var reply = await RefineAsync(token, key, Measure);

        RefusedField(reply).ShouldBe("measure");
        reply.Structured().GetProperty("error").GetProperty("message").GetString().ShouldBe("Only a Feature has a measure.");
    }

    // The parts left out come from the measure the tool read, so writing over someone else's newer one would undo their change.
    [Test]
    public async Task Refine_WhenMeasureChangedSinceRead_ShouldReportConflict()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, Measure);
        Interference.Before(new WorkItemChanges
        {
            Measure = new FieldSet<FeatureMeasure?>(new FeatureMeasure("Checkouts finished in one tap", "0 a week", "90 a week", "31 Dec 2026", "the checkout dashboard", null)),
        });

        var reply = await RefineAsync(token, key, """{"result":{"value":"62 a week","on":"2026-11-30"}}""");

        reply.IsToolError().ShouldBeTrue();
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Conflict);
        error.GetProperty("message").GetString()!.ShouldContain("changed measure");
        Interference.PatchCalls.ShouldBe(1);
        var measure = (await ItemAsync(token, key)).GetProperty("measure");
        measure.GetProperty("target").GetString().ShouldBe("90 a week");
        measure.TryGetProperty("result", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Refine_WhenOtherFieldChangedSinceRead_ShouldRetryAndKeepBoth()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CreateAsync(token, null);
        Interference.Before(new WorkItemChanges { Title = new FieldSet<string>("Retitled by a person") });

        (await RefineAsync(token, key, Measure)).IsToolError().ShouldBeFalse();

        Interference.PatchCalls.ShouldBe(2);
        var item = await ItemAsync(token, key);
        item.GetProperty("title").GetString().ShouldBe("Retitled by a person");
        item.GetProperty("measure").GetProperty("target").GetString().ShouldBe("50 a week");
    }

    [Test]
    public async Task GetBrief_ShouldShowTheMeasureAfterTheGoalOrSayThereIsNone()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        Host.ActAs(SeedIds.Users.Joel);
        var plan = PlanFixture.FeatureEditor;
        var key = (await PlanTreeSeed.SeedAsync(Host.Services, SeedIds.Projects.Ship, plan)).Feature;

        (await BriefAsync(token, key)).ShouldContain($"Goal: {plan.Feature.Goal}\n\nMeasure: none yet. capture_plan needs one.\n");

        (await RefineAsync(token, key, Measure)).IsToolError().ShouldBeFalse();
        (await BriefAsync(token, key)).ShouldContain($"Goal: {plan.Feature.Goal}\n\nMeasure: {Line}\n");
    }

    private static string? RefusedField(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue();
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        return error.GetProperty("field").GetString();
    }

    private async Task<string> CreateAsync(string token, string? measure)
    {
        var argument = measure is null ? "" : $",\"measure\":{measure}";
        var reply = await CallToolAsync(token, "create_feature", $$"""{"project":"SHIP","title":"Two-tap checkout","goal":"Sell more.","slug":"m-{{Guid.NewGuid():N}}"{{argument}}}""");
        reply.IsToolError().ShouldBeFalse();
        return reply.Structured().GetProperty("key").GetString()!;
    }

    private async Task<McpReply> RefineAsync(string token, string key, string measure)
        => await CallToolAsync(token, "refine_work_item", $$"""{"item":"{{key}}","measure":{{measure}}}""");

    private async Task<JsonElement> ItemAsync(string token, string key)
        => (await CallToolAsync(token, "get_work_item", $$"""{"key":"{{key}}"}""")).Structured();

    private async Task<string> BriefAsync(string token, string key)
        => (await CallToolAsync(token, "get_brief", $$"""{"item":"{{key}}"}""")).Structured().GetProperty("markdown").GetString()!;
}
