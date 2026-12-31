using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Application.Features.Demos.Feature.Runs;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.FeatureDemos;

// The Feature demo tools over the real services: the list's rows and bounds, and asking for a demo of a finished, analysed Feature.
[TestFixture]
public class ListFeatureDemosToolTests : FeatureDemoToolFixture
{
    private const string Tool = "list_feature_demos";

    private static readonly DateTimeOffset Delivered = new(2020, 10, 22, 10, 40, 0, TimeSpan.Zero);

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
    };

    private async Task<McpReply> ListAsync(string arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply;
    }

    private static IReadOnlyList<string?> Keys(McpReply reply)
        => reply.Structured().GetProperty("features").EnumerateArray().Select(row => row.GetProperty("key").GetString()).ToList();

    [Test]
    public async Task ListFeatureDemos_WhenThereAreMoreThanFifty_ShouldGiveTheTotal()
    {
        await using var database = await OpenDatabaseAsync();
        var (first, projectKey) = await ArrangeAsync(database);
        for (var i = 0; i < 50; i++)
        {
            await FeatureDemoRows.FinishedFeatureAsync(database, first.ProjectId, $"Feature {i}", TimeProvider.System.GetUtcNow().AddDays(-1));
        }

        var byDefault = await ListAsync($$"""{"project":"{{projectKey}}"}""");
        var most = await ListAsync($$"""{"project":"{{projectKey}}","limit":500}""");

        byDefault.Structured().GetProperty("total").GetInt32().ShouldBe(51);
        byDefault.ResultText().ShouldBe($"{projectKey}: 25 of 51 finished Features.");
        Keys(byDefault).Count.ShouldBe(25);
        Keys(byDefault)[0].ShouldBe(first.FeatureKey);
        Keys(most).Count.ShouldBe(50);
        most.Structured().GetProperty("total").GetInt32().ShouldBe(51);
    }

    [Test]
    public async Task ListFeatureDemos_ShouldGiveEachFeaturesDemoStatusAndAbsoluteLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, projectKey) = await ArrangeAsync(database);
        await FeatureDemoRows.ReadyAsync(database, feature, Delivered);

        var reply = await ListAsync($$"""{"project":"{{projectKey}}"}""");

        var result = reply.Structured();
        result.GetProperty("project").GetString().ShouldBe(projectKey);
        result.GetProperty("open_url").GetString().ShouldBe($"{BaseUrl}/p/{projectKey}/backlogs/features");
        var row = result.GetProperty("features").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("title").GetString().ShouldBe("Guest checkout");
        row.GetProperty("finished_at").GetString()!.ShouldEndWith("+00:00");
        row.GetProperty("demo_status").GetString().ShouldBe("ready");
        row.GetProperty("waits_for_analysis").GetBoolean().ShouldBeFalse();
        var tracked = ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Where(e => e.Name == UsageEventNames.FeatureDemosListed && e.ProjectId == feature.ProjectId);
        tracked.ShouldHaveSingleItem();
        row.GetProperty("length").GetString().ShouldNotBeNullOrWhiteSpace();
        row.GetProperty("demo_url").GetString().ShouldBe($"{BaseUrl}/p/{projectKey}/items/{feature.FeatureKey}/demo");
    }

    [Test]
    public async Task ListFeatureDemos_WhenADemoWaitsForItsAnalysis_ShouldSayBlockedAndWaiting()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, projectKey) = await ArrangeAsync(database);
        await FeatureDemoRows.WaitingAsync(database, feature, FeatureDemoGate.WaitingMessage);

        var reply = await ListAsync($$"""{"project":"{{projectKey}}","without_demo":true}""");

        var row = reply.Structured().GetProperty("features").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("demo_status").GetString().ShouldBe("blocked");
        row.GetProperty("waits_for_analysis").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ListFeatureDemos_WhenWithoutDemo_ShouldLeaveOutThoseWithAVideo()
    {
        await using var database = await OpenDatabaseAsync();
        var (withVideo, projectKey) = await ArrangeAsync(database);
        await FeatureDemoRows.ReadyAsync(database, withVideo, Delivered);
        var without = await FeatureDemoRows.FinishedFeatureAsync(database, withVideo.ProjectId, "No video yet");

        var reply = await ListAsync($$"""{"project":"{{projectKey}}","without_demo":true}""");

        Keys(reply).ShouldBe([without.FeatureKey]);
        reply.Structured().GetProperty("total").GetInt32().ShouldBe(1);
        reply.Structured().GetProperty("features")[0].GetProperty("demo_status").GetString().ShouldBe("none");
        reply.ResultText().ShouldBe($"{projectKey}: 1 of 1 finished Features with no demo video.");
    }

    [Test]
    public async Task ListFeatureDemos_WhenNotAMember_ShouldBeNotFound()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var notMine = await CallToolAsync(token, Tool, """{"project":"PART"}""");
        var unknown = await CallToolAsync(token, Tool, """{"project":"ZZZZ"}""");

        notMine.IsToolError().ShouldBeTrue(notMine.Body);
        notMine.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
        notMine.Structured().GetRawText().ShouldBe(unknown.Structured().GetRawText());
    }

    // End to end: the real gate, data reader, prompt and states. The hand-over makes the hidden item the list must not name.
    [Test]
    public async Task ListFeatureDemos_ShouldNeverNameTheHiddenDemoItem()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, projectKey) = await ArrangeAsync(database);
        await database.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, feature_id, created_by_user_id, agent_name, embedding_model, report_markdown, created_at)
            VALUES (@id, @ProjectId, 'feature', @FeatureId, @userId, 'Test agent', 'test-model', 'Test analysis.', @at)
            """,
            new { id = Guid.NewGuid(), feature.ProjectId, feature.FeatureId, userId = SeedIds.Users.Joel, at = TimeProvider.System.GetUtcNow() });
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var created = await CallToolAsync(token, "create_feature_demo", $$"""{"feature":"{{feature.FeatureKey}}"}""");
        var listed = await CallToolAsync(token, Tool, $$"""{"project":"{{projectKey}}"}""");

        created.IsToolError().ShouldBeFalse(created.Body);
        created.Texts()[1].ShouldContain(feature.FeatureKey);
        created.Texts()[1].ShouldContain(created.Structured().GetProperty("upload_url").GetString()!);
        var hidden = await database.QuerySingleAsync<(string Key, string Title)>(
            "SELECT w.key, w.title FROM feature_demo d JOIN work_item w ON w.id = d.work_item_id WHERE d.feature_id = @FeatureId", new { feature.FeatureId });
        created.Structured().GetRawText().ShouldNotContain($"{hidden.Key}\"");
        created.Structured().GetRawText().ShouldNotContain($"items/{hidden.Key}");
        listed.IsToolError().ShouldBeFalse(listed.Body);
        listed.Structured().GetProperty("features")[0].GetProperty("demo_status").GetString().ShouldBe("requested");
        listed.Body.ShouldNotContain($"{hidden.Key}\"");
        listed.Body.ShouldNotContain($"items/{hidden.Key}");
        listed.Body.ShouldNotContain(hidden.Title);
    }
}
