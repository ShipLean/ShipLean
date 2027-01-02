using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan and the Feature's measure, with the real shape rules, as Joel on SHIP: a plan needs one, sent or stored.
[TestFixture]
public class CapturePlanMeasureTests : McpFixture
{
    private const string Asks = "feature.measure: How is this Feature measured? Give feature.measure: what, today, target, by and source.";

    private static readonly FeatureMeasure Stored = new("Checkouts finished in two taps", "0 a week", "50 a week", "30 Nov 2026", "the checkout dashboard", null);
    private static readonly FeatureMeasure Sent = new("Orders placed from the phone", "3 a week", "40 a week", "31 Dec 2026", "the orders table", null);

    protected override bool WithProbeTools => false;

    [SetUp]
    public void ActAsJoel() => Host.ActAs(SeedIds.Users.Joel);

    private static JsonObject Json(FeatureMeasure measure) => new()
    {
        ["what"] = measure.What,
        ["today"] = measure.Today,
        ["target"] = measure.Target,
        ["by"] = measure.By,
        ["source"] = measure.Source,
    };

    private static JsonObject Args(JsonObject feature)
    {
        var arguments = PlanFixture.FeatureEditor.Arguments();
        arguments["project"] = "SHIP";
        arguments["feature"] = feature;
        return arguments;
    }

    private async Task<McpReply> PreviewAsync(JsonObject arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());

    private async Task<McpReply> ApplyAsync(JsonObject arguments, string plan)
    {
        var apply = (JsonObject)arguments.DeepClone();
        apply["plan"] = plan;
        return await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "capture_plan", apply.ToJsonString());
    }

    private async Task<string> PlanOfAsync(JsonObject arguments)
    {
        var preview = await PreviewAsync(arguments);
        preview.IsToolError().ShouldBeFalse(preview.Body);
        return preview.Structured().GetProperty("plan").GetString()!;
    }

    private async Task<string> PreviewAndApplyAsync(JsonObject arguments)
    {
        var applied = await ApplyAsync(arguments, await PlanOfAsync(arguments));
        applied.IsToolError().ShouldBeFalse(applied.Body);
        return applied.Structured().GetProperty("feature").GetString()!;
    }

    private static (string Field, string Message) Refusal(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("field").GetString()!, error.GetProperty("message").GetString()!);
    }

    private async Task<WorkItemSnapshot> SnapshotAsync(string key)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @key", new { key });
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().GetAsync(id);
    }

    private async Task<int> CountChildrenAsync(string key)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM work_item child JOIN work_item parent ON parent.id = child.parent_id WHERE parent.key = @key", new { key });
    }

    private async Task<string> CreateFeatureAsync(string title, FeatureMeasure? measure)
    {
        using var scope = Host.Services.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().CreateAsync(
            new WorkItemCreate(SeedIds.Projects.Ship, WorkItemTypeId.Feature, title, null, null, new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(measure) }) { Goal = "A goal." },
            WriteOptions.User);
        return outcome.Written!.Key;
    }

    [Test]
    public async Task CapturePlan_NewFeatureWithoutMeasure_ShouldAskForOne()
    {
        var reply = await PreviewAsync(Args(new JsonObject { ["title"] = "Never measured" }));

        var (field, message) = Refusal(reply);
        field.ShouldBe("feature.measure");
        message.ShouldStartWith(Asks);
    }

    [Test]
    public async Task CapturePlan_NewFeatureWithMeasure_ShouldStoreIt()
    {
        var key = await PreviewAndApplyAsync(Args(new JsonObject { ["title"] = "Measured from the start", ["measure"] = Json(Sent) }));

        (await SnapshotAsync(key)).Measure.ShouldBe(Sent);
    }

    [Test]
    public async Task CapturePlan_ExistingFeatureWithStoredMeasure_ShouldKeepIt()
    {
        var key = await CreateFeatureAsync("Measured already", Stored);

        await PreviewAndApplyAsync(Args(new JsonObject { ["key"] = key }));

        (await SnapshotAsync(key)).Measure.ShouldBe(Stored);
    }

    [Test]
    public async Task CapturePlan_ExistingFeatureWithSentMeasure_ShouldStoreIt()
    {
        var key = await CreateFeatureAsync("Measured by its plan", null);

        await PreviewAndApplyAsync(Args(new JsonObject { ["key"] = key, ["measure"] = Json(Sent) }));

        (await SnapshotAsync(key)).Measure.ShouldBe(Sent);
    }

    [Test]
    public async Task CapturePlan_SentMeasureOverOneWithAResult_ShouldReplaceThePartsAndKeepTheResultWithoutItsVerdict()
    {
        var result = new FeatureMeasureResult("12 a week", new DateOnly(2026, 10, 20), false);
        var key = await CreateFeatureAsync("Measured again", Stored with { Result = result });

        await PreviewAndApplyAsync(Args(new JsonObject { ["key"] = key, ["measure"] = Json(Sent) }));

        (await SnapshotAsync(key)).Measure.ShouldBe(Sent with { Result = result with { Met = null } });
    }

    [Test]
    public async Task CapturePlan_RetryWhenTheFeatureHasTheBranchButNoMeasure_ShouldStoreTheMeasure()
    {
        var key = await CreateFeatureAsync("Patch never landed", null);
        var arguments = Args(new JsonObject { ["key"] = key, ["measure"] = Json(Sent) });
        var plan = await PlanOfAsync(arguments);
        (await ApplyAsync(arguments, plan)).IsToolError().ShouldBeFalse();
        var children = await CountChildrenAsync(key);
        // As if the Feature already had the plan's branch and the first apply stopped before its patch.
        var snapshot = await SnapshotAsync(key);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().PatchAsync(
                snapshot.Id, new WorkItemPatch(snapshot.Revision, new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(null) }), WriteOptions.User);
        }

        var retry = await ApplyAsync(arguments, plan);

        retry.IsToolError().ShouldBeFalse(retry.Body);
        (await SnapshotAsync(key)).Measure.ShouldBe(Sent);
        (await CountChildrenAsync(key)).ShouldBe(children);
    }

    [Test]
    public async Task CapturePlan_ExistingFeatureWithNeither_ShouldAskAtThePreview()
    {
        var key = await CreateFeatureAsync("No measure anywhere", null);

        var reply = await PreviewAsync(Args(new JsonObject { ["key"] = key }));

        var (field, message) = Refusal(reply);
        field.ShouldBe("feature.measure");
        message.ShouldStartWith(Asks);
    }

    [Test]
    public async Task CapturePlan_MeasureClearedAfterThePreview_ShouldAskAtTheApplyAndCreateNothing()
    {
        var key = await CreateFeatureAsync("Measure cleared", Stored);
        var arguments = Args(new JsonObject { ["key"] = key });
        var plan = await PlanOfAsync(arguments);
        var snapshot = await SnapshotAsync(key);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().PatchAsync(
                snapshot.Id, new WorkItemPatch(snapshot.Revision, new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(null) }), WriteOptions.User);
        }

        var reply = await ApplyAsync(arguments, plan);

        var (field, message) = Refusal(reply);
        field.ShouldBe("feature.measure");
        message.ShouldStartWith(Asks);
        (await CountChildrenAsync(key)).ShouldBe(0);
    }

    [Test]
    public async Task CapturePlan_PlaceholderInTheMeasure_ShouldNameThePart()
    {
        var key = await CreateFeatureAsync("Placeholder sent", Stored);
        var measure = Json(Sent with { Target = "40 a week (to confirm)" });

        foreach (var (feature, hint) in new[]
        {
            (new JsonObject { ["title"] = "Placeholder" }, ""),
            (new JsonObject { ["key"] = key }, " Send the whole measure, or leave it out to keep the Feature's own."),
        })
        {
            feature["measure"] = measure.DeepClone();
            var (field, message) = Refusal(await PreviewAsync(Args(feature)));
            field.ShouldBe("feature.measure.target");
            message.ShouldBe($"feature.measure.target: The measure's target can't be \"40 a week (to confirm)\". Decide it now; the owner can change it later.{hint}");
        }

        (await SnapshotAsync(key)).Measure.ShouldBe(Stored);
    }
}
