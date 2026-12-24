using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

// The wire contract the real ICursorAgentsApi must meet: each method is driven against FakeCursorServer, whose canned bodies pin the shapes.
// These are RED (the client answers NotConfigured) until the task "Cursor HTTP client", SHIP-2690 (story SHIP-2689, wave 1 run lane) lands; that task
// turns them green without changing them.
[TestFixture]
public class CursorAgentsApiContractTests : ApiFixture
{
    private const string Bearer = "key-123";

    private FakeCursorServer _server = null!;
    private ICursorAgentsApi _api = null!;
    private CursorCall _call = null!;

    [SetUp]
    public async Task Arrange()
    {
        _server = await FakeCursorServer.StartAsync();
        _api = Host.Services.GetRequiredService<ICursorAgentsApi>();
        _call = new CursorCall(_server.Url, Bearer);
    }

    [TearDown]
    public async Task DisposeServer() => await _server.DisposeAsync();

    [Test]
    public async Task MintSubTokenAsync_WhenAskedForAnEmail_ShouldPostForUserEmailAndReadTheToken()
    {
        var token = await _api.MintSubTokenAsync(_call, "ana@example.com");

        token.ShouldBe(new CursorSubToken(CursorWire.SubToken, DateTimeOffset.Parse(CursorWire.SubTokenExpiresAt, System.Globalization.CultureInfo.InvariantCulture)));
        var seen = Single(CursorWire.MintSubToken);
        seen.Bearer.ShouldBe(Bearer);
        JsonNode.Parse(seen.Body)!["forUserEmail"]!.GetValue<string>().ShouldBe("ana@example.com");
    }

    [Test]
    public async Task CreateAgentAsync_WhenCreated_ShouldPostTheAgentBodyAndReadTheIds()
    {
        var create = new CursorAgentCreate(
            CursorWire.AgentId,
            "Fix it",
            "composer-2",
            new CursorEnv("pool", "team-pool"),
            [new CursorRepo("https://git/r", "main")],
            [
                new CursorMcpServer("shiplean", "http", Url: CursorWire.McpUrl, Headers: new Dictionary<string, string> { ["Authorization"] = $"Bearer {CursorWire.McpToken}" }),
                new CursorMcpServer("shiplean-relay", "stdio", "python3", ["relay.py", "--agent"], new Dictionary<string, string> { ["SHIPLEAN_TOKEN"] = CursorWire.McpToken }),
            ],
            true);

        var created = await _api.CreateAgentAsync(_call, create);

        created.ShouldBe(new CursorAgentCreated(CursorWire.AgentId, CursorWire.RunId, CursorWire.AgentUrl));
        var seen = Single(CursorWire.CreateAgent);
        seen.Bearer.ShouldBe(Bearer);
        var body = JsonNode.Parse(seen.Body)!;
        body["agentId"]!.GetValue<string>().ShouldBe(CursorWire.AgentId);
        body["prompt"]!["text"]!.GetValue<string>().ShouldBe("Fix it");
        body["model"]!["id"]!.GetValue<string>().ShouldBe("composer-2");
        body["env"]!["type"]!.GetValue<string>().ShouldBe("pool");
        body["env"]!["name"]!.GetValue<string>().ShouldBe("team-pool");
        body["repos"]![0]!["url"]!.GetValue<string>().ShouldBe("https://git/r");
        body["repos"]![0]!["startingRef"]!.GetValue<string>().ShouldBe("main");
        JsonNode.DeepEquals(body["mcpServers"], JsonNode.Parse($"[{CursorWire.McpHttpServerJson},{CursorWire.McpStdioServerJson}]")).ShouldBeTrue();
        body["autoCreatePR"]!.GetValue<bool>().ShouldBeTrue();
    }

    [Test]
    public async Task CreateAgentAsync_WhenModelAndEnvAreNull_ShouldLeaveTheirKeysOutOfTheBody()
    {
        await _api.CreateAgentAsync(_call, new CursorAgentCreate(CursorWire.AgentId, "Fix it", null, null, [], [], false));

        var body = JsonNode.Parse(Single(CursorWire.CreateAgent).Body)!.AsObject();
        body.ContainsKey("model").ShouldBeFalse();
        body.ContainsKey("env").ShouldBeFalse();
        body["autoCreatePR"]!.GetValue<bool>().ShouldBeFalse();
    }

    [Test]
    public async Task CreateRunAsync_WhenNotSteering_ShouldLeaveDeliveryOutOfTheBody()
    {
        await _api.CreateRunAsync(_call, CursorWire.AgentId, new CursorRunCreate("Next", false));

        var body = JsonNode.Parse(Single(CursorWire.CreateRun).Body)!.AsObject();
        body["prompt"]!["text"]!.GetValue<string>().ShouldBe("Next");
        body.ContainsKey("delivery").ShouldBeFalse();
    }

    [Test]
    public async Task CreateRunAsync_WhenSteering_ShouldPostTheTextWithSteerDelivery()
    {
        _server.Answer(CursorWire.CreateRun, 202, CursorWire.SteeredRunBody);
        var created = await _api.CreateRunAsync(_call, CursorWire.AgentId, new CursorRunCreate("Also do X", true));

        created.ShouldBe(new CursorRunCreated("run-2"));
        var seen = Single(CursorWire.CreateRun);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/runs");
        seen.Bearer.ShouldBe(Bearer);
        var body = JsonNode.Parse(seen.Body)!;
        body["prompt"]!["text"]!.GetValue<string>().ShouldBe("Also do X");
        body["delivery"]!.GetValue<string>().ShouldBe("steer");
    }

    [Test]
    public async Task CancelRunAsync_WhenCancelled_ShouldPostTheCancelRoute()
    {
        await _api.CancelRunAsync(_call, CursorWire.AgentId, CursorWire.RunId);

        var seen = Single(CursorWire.CancelRun);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/runs/{CursorWire.RunId}/cancel");
        seen.Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task ArchiveAsync_WhenArchived_ShouldPostTheArchiveRoute()
    {
        await _api.ArchiveAsync(_call, CursorWire.AgentId);

        var seen = Single(CursorWire.Archive);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/archive");
        seen.Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task UnarchiveAsync_WhenUnarchived_ShouldPostTheUnarchiveRoute()
    {
        await _api.UnarchiveAsync(_call, CursorWire.AgentId);

        var seen = Single(CursorWire.Unarchive);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/unarchive");
        seen.Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheRunStreams_ShouldYieldEachSseEventAsKindTextAndStatus()
    {
        var events = new List<CursorRunEvent>();
        await foreach (var runEvent in _api.StreamRunAsync(_call, CursorWire.AgentId, CursorWire.RunId))
        {
            events.Add(runEvent);
        }

        events.ShouldBe(
        [
            new CursorRunEvent("thought", "Reading the item", null),
            new CursorRunEvent("action", "Edited Program.cs", null),
            new CursorRunEvent("response", "Done.", null),
            new CursorRunEvent("status", null, "FINISHED"),
        ]);
        var seen = Single(CursorWire.StreamRun);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/runs/{CursorWire.RunId}/stream");
        seen.Bearer.ShouldBe(Bearer);
        seen.Headers["Accept"].ShouldContain("text/event-stream");
    }

    [Test]
    public async Task StreamRunAsync_WhenTheRunFails_ShouldYieldTheErrorEventAndSkipTheKeepAlive()
    {
        _server.Answer(CursorWire.StreamRun, 200, CursorWire.StreamFailedBody, CursorWire.SseType);
        var events = new List<CursorRunEvent>();

        await foreach (var runEvent in _api.StreamRunAsync(_call, CursorWire.AgentId, CursorWire.RunId))
        {
            events.Add(runEvent);
        }

        events.ShouldBe(
        [
            new CursorRunEvent("thought", "Trying", null),
            new CursorRunEvent("error", "Boom", null),
            new CursorRunEvent("status", null, "ERROR"),
        ]);
    }

    [Test]
    public async Task GetRunAsync_WhenAsked_ShouldGetTheRunAndReadItsStatus()
    {
        var run = await _api.GetRunAsync(_call, CursorWire.AgentId, CursorWire.RunId);

        run.ShouldBe(new CursorRun("FINISHED", "Opened a pull request."));
        var seen = Single(CursorWire.GetRun);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/runs/{CursorWire.RunId}");
        seen.Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task GetUsageAsync_WhenAsked_ShouldGetUsageForTheRunAndReadTheTokens()
    {
        var usage = await _api.GetUsageAsync(_call, CursorWire.AgentId, CursorWire.RunId);

        usage.ShouldBe(new CursorUsage(1200, 340, null));
        var seen = Single(CursorWire.GetUsage);
        seen.Path.ShouldBe($"/v1/agents/{CursorWire.AgentId}/usage");
        seen.Query.ShouldBe($"runId={CursorWire.RunId}");
        seen.Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task ListModelsAsync_WhenAsked_ShouldGetModelsAndReadIdAndName()
    {
        var models = await _api.ListModelsAsync(_call);

        models.ShouldBe([new CursorModel("composer-2", "Composer 2"), new CursorModel("claude-sonnet", "Sonnet")]);
        Single(CursorWire.ListModels).Bearer.ShouldBe(Bearer);
    }

    [Test]
    public async Task MintSubTokenAsync_WhenCursorAnswers401_ShouldThrowAnAuthRefusalWithTheStatusAndBody()
    {
        _server.Answer(CursorWire.MintSubToken, 401, CursorWire.ErrorBody);

        var refused = await Should.ThrowAsync<CursorApiException>(() => _api.MintSubTokenAsync(_call, "ana@example.com"));

        refused.Status.ShouldBe(401);
        refused.Kind.ShouldBe(CursorRefusalKind.Auth);
        refused.Body.ShouldBe(CursorWire.ErrorBody);
    }

    [Test]
    public async Task CreateAgentAsync_WhenCursorAnswers409_ShouldThrowADuplicateRefusal()
    {
        _server.Answer(CursorWire.CreateAgent, 409, CursorWire.ErrorBody);
        var create = new CursorAgentCreate(CursorWire.AgentId, "Fix it", null, null, [], [], false);

        var refused = await Should.ThrowAsync<CursorApiException>(() => _api.CreateAgentAsync(_call, create));

        refused.Status.ShouldBe(409);
        refused.Body.ShouldBe(CursorWire.ErrorBody);
        refused.Kind.ShouldBe(CursorRefusalKind.Duplicate);
    }

    [Test]
    public async Task GetRunAsync_WhenCursorAnswers503_ShouldThrowATransientRefusal()
    {
        _server.Answer(CursorWire.GetRun, 503, "unavailable");

        var refused = await Should.ThrowAsync<CursorApiException>(() => _api.GetRunAsync(_call, CursorWire.AgentId, CursorWire.RunId));

        refused.Status.ShouldBe(503);
        refused.Kind.ShouldBe(CursorRefusalKind.Transient);
        refused.Body.ShouldBe("unavailable");
    }

    [Test]
    public async Task ListModelsAsync_WhenTheServerIsUnreachable_ShouldThrowATransientRefusalWithNoStatus()
    {
        var closed = new CursorCall(await ClosedOriginAsync(), Bearer);

        var refused = await Should.ThrowAsync<CursorApiException>(() => _api.ListModelsAsync(closed));

        refused.Status.ShouldBeNull();
        refused.Kind.ShouldBe(CursorRefusalKind.Transient);
    }

    // An origin nothing listens on: a server is started to learn a free port, then stopped.
    private static async Task<string> ClosedOriginAsync()
    {
        await using var gone = await FakeCursorServer.StartAsync();
        return gone.Url;
    }

    private FakeCursorServer.ReceivedCursorRequest Single(string route) => _server.Received.Single(r => r.Route == route);
}
