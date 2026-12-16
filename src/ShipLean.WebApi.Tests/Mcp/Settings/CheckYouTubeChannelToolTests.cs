using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Integrations;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// check_youtube_channel over the real connection service with the fake YouTube client: it shows what the tool does with YouTube's answers, not that
// Google gives them.
[TestFixture]
public class CheckYouTubeChannelToolTests : SettingsToolFixture
{
    private const string Tool = "check_youtube_channel";
    private FaultingYouTubeClient _client = new();
    private readonly FixedYouTubeSettings _settings = new();

    protected override Action<IServiceCollection>? ConfigureTestServices
    {
        get
        {
            var mcp = base.ConfigureTestServices;
            return services =>
            {
                mcp?.Invoke(services);
                services.RemoveAll<IYouTubeClient>();
                services.AddScoped<IYouTubeClient>(_ => _client);
                services.RemoveAll<IYouTubeSettings>();
                services.AddSingleton<IYouTubeSettings>(_settings);
            };
        }
    }

    [SetUp]
    public void Reset()
    {
        _client = new FaultingYouTubeClient();
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
    }

    private sealed record Arranged(ArrangedProject Project, string RefreshToken, string StoredToken);

    private async Task<Arranged> ArrangeAsync(string status = "pending", string? visibility = null)
    {
        var project = await ProjectAsync();
        var issued = await _client.Inner.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
        var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, visibility, refresh_token, connected_by)
            VALUES (@id, @projectId, @status, 'UC-fake-channel', 'Fake channel', @visibility, @stored, @user)
            """,
            new { id = Guid.NewGuid(), projectId = project.Id, status, visibility, stored, user = SeedIds.Users.Joel });
        return new Arranged(project, issued.RefreshToken, stored);
    }

    // Mutation: run the check on the preview.
    [Test]
    public async Task Check_WhenPreviewed_ShouldSayItUploadsForRealAndUploadNothing()
    {
        var (project, _, _) = await ArrangeAsync();

        var reply = await CallAsync(Tool, project, """{"visibility":"unlisted"}""");

        var preview = reply.Structured();
        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        preview.GetProperty("channel").GetString().ShouldBe("Fake channel");
        preview.GetProperty("passed").ValueKind.ShouldBe(JsonValueKind.Null);
        reply.ResultText().ShouldContain("real 2-second test video");
        reply.ResultText().ShouldContain("100 uploads a day");
        _client.Inner.Uploads.ShouldBeEmpty();
        (await SettingsAsync(project, "youtube")).GetProperty("status").GetString().ShouldBe("pending");
    }

    [Test]
    public async Task Check_WhenAppliedAndYouTubeAgrees_ShouldConnectAndDeleteTheTestVideo()
    {
        var (project, refreshToken, storedToken) = await ArrangeAsync();
        const string arguments = """{"visibility":"unlisted"}""";

        var reply = await CallAsync(Tool, project, arguments, plan: await PlanAsync(Tool, project, arguments));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("passed").GetBoolean().ShouldBeTrue();
        result.GetProperty("status").GetString().ShouldBe("connected");
        _client.Inner.Deletes.ShouldBe([_client.Inner.Uploads.ShouldHaveSingleItem().VideoId]);
        var read = await CallAsync("project_settings", project, "{}", TestUser.Priya);
        var youTube = read.Structured().GetProperty("youtube");
        youTube.GetProperty("status").GetString().ShouldBe("connected");
        youTube.GetProperty("visibility").GetString().ShouldBe("unlisted");
        foreach (var secret in new[] { refreshToken, storedToken, "client-secret" })
        {
            reply.Body.ShouldNotContain(secret);
            read.Body.ShouldNotContain(secret);
        }
    }

    [Test]
    public async Task Check_WhenConnectedAndVisibilityGiven_ShouldChangeIt()
    {
        var (project, _, _) = await ArrangeAsync("connected", "unlisted");
        const string arguments = """{"visibility":"private"}""";

        await OkAsync(Tool, project, arguments, plan: await PlanAsync(Tool, project, arguments));

        (await SettingsAsync(project, "youtube")).GetProperty("visibility").GetString().ShouldBe("private");
    }

    [Test]
    public async Task Check_WhenConnectedAndNoVisibility_ShouldCheckTheOneItHas()
    {
        var (project, _, _) = await ArrangeAsync("connected", "unlisted");

        (await OkAsync(Tool, project, "{}")).GetProperty("visibility").GetString().ShouldBe("unlisted");
    }

    // A refused check is an answer, with the reason the settings page shows.
    [Test]
    public async Task Check_WhenYouTubeFails_ShouldReturnThePendingChannelAndTheReason()
    {
        var (project, _, _) = await ArrangeAsync("connected", "unlisted");
        var plan = await PlanAsync(Tool, project, "{}");
        _client.ReadBackThrows = new YouTubeFailureException(YouTubeFailureKind.Network, "YouTube could not be reached.");

        var result = await OkAsync(Tool, project, "{}", plan: plan);

        result.GetProperty("passed").GetBoolean().ShouldBeFalse();
        result.GetProperty("status").GetString().ShouldBe("pending");
        result.GetProperty("refusal").GetString().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task Check_WhenNotAdmin_ShouldRefusePreviewAndApplyAndUploadNothing()
    {
        var (project, _, _) = await ArrangeAsync();
        const string arguments = """{"visibility":"unlisted"}""";
        var plan = await PlanAsync(Tool, project, arguments);

        Error(await CallAsync(Tool, project, arguments, TestUser.Priya)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        Error(await CallAsync(Tool, project, arguments, TestUser.Priya, plan)).Code.ShouldBe(ApiErrorCodes.Forbidden);

        _client.Inner.Uploads.ShouldBeEmpty();
    }

    [Test]
    public async Task Check_WhenVisibilityDiffersFromThePreview_ShouldRefuseAndUploadNothing()
    {
        var (project, _, _) = await ArrangeAsync();
        var plan = await PlanAsync(Tool, project, """{"visibility":"unlisted"}""");

        Error(await CallAsync(Tool, project, """{"visibility":"public"}""", plan: plan)).Field.ShouldBe("plan");

        _client.Inner.Uploads.ShouldBeEmpty();
    }

    [Test]
    public async Task Check_WhenPendingAndNoVisibility_ShouldAskForOne()
    {
        var (project, _, _) = await ArrangeAsync();

        Error(await CallAsync(Tool, project, "{}")).Field.ShouldBe("visibility");
    }

    [Test]
    public async Task Check_WhenNoChannel_ShouldPointToTheSettingsPage()
    {
        var error = Error(await CallAsync(Tool, await ProjectAsync(), """{"visibility":"unlisted"}"""));

        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        error.Message.ShouldContain("Connect YouTube");
    }

    [Test]
    public async Task Check_WhenYouTubeOffOnTheInstance_ShouldBeNotFound()
    {
        _settings.Client = null;

        Error(await CallAsync(Tool, await ProjectAsync(), """{"visibility":"unlisted"}""")).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Check_WhenApplied_ShouldCountTheSettingsPagesEventOnMcp()
    {
        var (project, _, _) = await ArrangeAsync();
        const string arguments = """{"visibility":"unlisted"}""";

        await OkAsync(Tool, project, arguments, plan: await PlanAsync(Tool, project, arguments));

        var changed = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ProjectYouTubeChanged && e.ProjectId == project.Id, Wait);
        changed.Surface.ShouldBe(UsageSurface.Mcp);
    }
}
