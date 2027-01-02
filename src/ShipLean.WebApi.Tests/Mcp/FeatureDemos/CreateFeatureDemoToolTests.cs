using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.FeatureDemos;

// create_feature_demo over a runs double: what the tool resolves, refuses and passes on, and what its reply leaves out.
[TestFixture]
public class CreateFeatureDemoToolTests : FeatureDemoToolFixture
{
    private const string Tool = "create_feature_demo";
    private const string Instructions = "# Film it\n\nThe one set of instructions.\n\n## Files\n\n- a file";
    private const string UploadUrl = "https://planner.example.com/api/uploads/demo?token=up123";
    private const string HiddenKey = "HIDE-9001";

    private static readonly DateTimeOffset Expires = new(2031, 5, 14, 9, 30, 0, TimeSpan.Zero);

    private readonly FakeFeatureDemoRuns _runs = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<IFeatureDemoRuns>();
        services.AddSingleton<IFeatureDemoRuns>(_runs);
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public void ResetRuns() => _runs.Clear();

    private static FeatureDemoHandover Handover(FeatureDemoArranged feature)
        => new(
            feature.FeatureId, feature.FeatureKey, HiddenKey, $"{BaseUrl}/p/X/items/{HiddenKey}", $"{BaseUrl}/p/X/items/{feature.FeatureKey}/demo", UploadUrl, Expires, 157286400,
            new DemoBrand(true, null, null, null, null, true, string.Empty, "The logo is a fallback."), Instructions);

    [Test]
    public async Task CreateFeatureDemo_WhenAsked_ShouldReturnInstructionsAndALinkOnce()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, projectKey) = await ArrangeAsync(database);
        _runs.AgentReply = Handover(feature);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, $$"""{"feature":"{{feature.FeatureKey.ToLowerInvariant()}}"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.ResultText().ShouldBe($"{feature.FeatureKey}: the demo instructions follow. Upload before 2031-05-14 09:30 UTC; the link works once.");
        reply.Texts().Count.ShouldBe(3);
        reply.Texts()[1].ShouldBe(Instructions);
        reply.Structured().GetRawText().ShouldNotContain("set of instructions");
        var result = reply.Structured();
        result.GetProperty("project").GetString().ShouldBe(projectKey);
        result.GetProperty("open_url").GetString().ShouldBe($"{BaseUrl}/p/X/items/{feature.FeatureKey}/demo");
        result.GetProperty("feature").GetString().ShouldBe(feature.FeatureKey);
        result.GetProperty("title").GetString().ShouldBe("Guest checkout");
        result.GetProperty("upload_url").GetString().ShouldBe(UploadUrl);
        result.GetProperty("upload_expires_at").GetDateTimeOffset().ShouldBe(Expires);
        result.GetProperty("max_video_bytes").GetInt64().ShouldBe(157286400);
        result.GetProperty("command").GetString().ShouldBe($"curl --fail-with-body -F chapters=@chapters.json -F script=@script.md -F thumbnail=@thumbnail.png -F video=@demo.mp4 '{UploadUrl}'");
        result.GetProperty("brand").GetProperty("logo_fallback_reason").GetString().ShouldBe("The logo is a fallback.");
        reply.Body.ShouldNotContain(HiddenKey);
        var call = _runs.Calls.ShouldHaveSingleItem();
        call.FeatureId.ShouldBe(feature.FeatureId);
        call.BaseUrl.ShouldBe(BaseUrl);
        call.AgentStamp.ShouldNotBeNullOrWhiteSpace();
        call.AuthorizationId.ShouldNotBeNull();
        var tracked = Usage.Events.Where(e => e.Name == UsageEventNames.FeatureDemoCreated && e.ProjectId == feature.ProjectId).ShouldHaveSingleItem();
        tracked.Properties.Values.ShouldNotContain(HiddenKey);
    }

    [Test]
    public async Task CreateFeatureDemo_WhenItemIsAStory_ShouldRefuseNamingItsType()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, _) = await ArrangeAsync(database);
        var story = await ItemKeyAsync(database, feature.ProjectId, "story");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, $$"""{"feature":"{{story}}"}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        error.GetProperty("field").GetString().ShouldBe("feature");
        error.GetProperty("message").GetString().ShouldBe($"{story} is a User Story, not a Feature. Give the key of a Feature.");
        _runs.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task CreateFeatureDemo_WhenItemIsAnEpic_ShouldSayAn()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, _) = await ArrangeAsync(database);
        var epic = await ItemKeyAsync(database, feature.ProjectId, "epic");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, $$"""{"feature":"{{epic}}"}""");

        reply.Structured().GetProperty("error").GetProperty("message").GetString().ShouldBe($"{epic} is an Epic, not a Feature. Give the key of a Feature.");
    }

    [Test]
    public async Task CreateFeatureDemo_WhenItemIsAHiddenItem_ShouldNotRepeatItsKey()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, _) = await ArrangeAsync(database);
        var hidden = await ItemKeyAsync(database, feature.ProjectId, "bau");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, $$"""{"feature":"{{hidden}}"}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        reply.Body.ShouldNotContain(hidden);
        _runs.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task CreateFeatureDemo_WhenThereIsNoAnalysis_ShouldPassOnTheRefusal()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, _) = await ArrangeAsync(database);
        _runs.Refusal = ApiException.Conflict(FeatureDemoEligibility.NoAnalysisMessage);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), Tool, $$"""{"feature":"{{feature.FeatureKey}}"}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Conflict);
        error.GetProperty("message").GetString().ShouldBe(FeatureDemoEligibility.NoAnalysisMessage);
    }

    [Test]
    public async Task CreateFeatureDemo_WhenNotAMember_ShouldBeNotFound()
    {
        await using var database = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Part).WithType("feature").WithTitle("Foreign feature").InsertAsync(database);
        var foreign = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var notMine = await CallToolAsync(token, Tool, $$"""{"feature":"{{foreign}}"}""");
        var unknown = await CallToolAsync(token, Tool, """{"feature":"PART-99999"}""");

        notMine.IsToolError().ShouldBeTrue(notMine.Body);
        notMine.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
        notMine.Structured().GetRawText().ShouldBe(unknown.Structured().GetRawText());
        _runs.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task CreateFeatureDemo_WhenTheOnlyHostIsAClusterName_ShouldRefuse()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, _) = await ArrangeAsync(database);
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = 'http://non-prod.shiplean.svc:8080'");
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = ''");

        var reply = await CallToolAsync(token, Tool, $$"""{"feature":"{{feature.FeatureKey}}"}""", request => request.Headers.Host = "non-prod.shiplean.svc:8080");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        error.GetProperty("message").GetString().ShouldStartWith("There is no upload URL:");
        _runs.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task CreateFeatureDemo_WhenReadScopeOnly_ShouldBeStepUpWhileTheListAnswers()
    {
        await using var database = await OpenDatabaseAsync();
        var (feature, projectKey) = await ArrangeAsync(database);
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var created = await CallToolAsync(token, Tool, $$"""{"feature":"{{feature.FeatureKey}}"}""");
        var listed = await CallToolAsync(token, "list_feature_demos", $$"""{"project":"{{projectKey}}"}""");

        created.Status.ShouldBe(HttpStatusCode.Forbidden);
        created.WwwAuthenticate.ShouldContain("insufficient_scope");
        listed.IsToolError().ShouldBeFalse(listed.Body);
        _runs.Calls.ShouldBeEmpty();
    }
}
