using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Logging;
using ShipLean.TestSupport.Secrets;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.AgentDispatch.RunLogs;

// D5 and D10: a session's run log is an item attachment that only project admins can list, read over MCP or download; to a member it is
// not there. C11: the agent-log link's token reaches no log line, trace attribute, usage event, panel JSON or get_work_item result.
// Joel is the project's admin and Priya a member. Not parallel: the trace capture needs the OTLP endpoint through the process environment.
[TestFixture]
[NonParallelizable]
public class AgentRunLogVisibilityTests : McpFixture
{
    private const string EndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private readonly RecordedLogs _logs = new();
    private readonly List<string> _spanAttributes = [];
    private readonly List<IDisposable> _listeners = [];
    private string? _previousEndpoint;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.RemoveAll<ILoggerFactory>();
        services.AddSingleton<ILoggerFactory>(_logs);
    };

    protected override Task BeforeHostStartAsync()
    {
        _previousEndpoint = Environment.GetEnvironmentVariable(EndpointKey);
        Environment.SetEnvironmentVariable(EndpointKey, "http://127.0.0.1:1");
        var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_spanAttributes)
                {
                    _spanAttributes.AddRange(SecretLeakAssert.Attributes(activity));
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        _listeners.Add(listener);
        return Task.CompletedTask;
    }

    protected override Task AfterHostStopAsync()
    {
        Environment.SetEnvironmentVariable(EndpointKey, _previousEndpoint);
        return Task.CompletedTask;
    }

    [OneTimeTearDown]
    public void StopListening() => _listeners.ForEach(listener => listener.Dispose());

    private async Task<(AgentRunLogArrange Arranged, Guid RunLogId, string Name)> UploadedAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentRunLogArrange.StartAsync(database, Api.ActingAs(TestUser.Joel));
        using var upload = await Client.SendAsync(AgentRunLogArrange.Upload(arranged.PathAndQuery, AgentRunLogArrange.Text("relay-host.internal:8443 said no\n")));
        upload.StatusCode.ShouldBe(HttpStatusCode.OK, await upload.Content.ReadAsStringAsync());
        await arranged.EndAsFailedAsync(database);
        return (arranged, (await arranged.RunLogIdAsync(database))!.Value, $"agent-run-{arranged.SessionId}.log");
    }

    private async Task<List<Guid>> ListedAsync(TestUser user, Guid itemId)
    {
        using var response = await Api.ActingAs(user).GetAsync($"api/work-items/{itemId}/attachments");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return [.. JsonDocument.Parse(text).RootElement.EnumerateArray().Select(a => a.GetProperty("id").GetGuid())];
    }

    private async Task<List<string>> McpListedAsync(TestUser user, string key)
    {
        var reply = await CallToolAsync(await TokenAsync(user, ReadOnly), "get_work_item", $$"""{"key":"{{key}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return [.. reply.Structured().GetProperty("attachments").EnumerateArray().Select(a => a.GetProperty("name").GetString()!)];
    }

    private async Task<McpReply> ReadAsync(TestUser user, string key, string name)
        => await CallToolAsync(await TokenAsync(user, ReadOnly), "read_attachment", $$"""{"item":"{{key}}","name":"{{name}}"}""");

    // Mutation: drop the filter from the item's attachment list.
    [Test]
    public async Task RunLog_WhenMember_ShouldNotBeListedReadOrDownloaded()
    {
        var (arranged, runLogId, name) = await UploadedAsync();

        var listed = await ListedAsync(TestUser.Priya, arranged.ItemId);
        var mcpListed = await McpListedAsync(TestUser.Priya, arranged.ItemKey);
        var read = await ReadAsync(TestUser.Priya, arranged.ItemKey, name);
        using var download = await Api.ActingAs(TestUser.Priya).GetAsync($"api/attachments/{runLogId}/content");

        listed.ShouldNotContain(runLogId);
        mcpListed.ShouldNotContain(name);
        read.IsToolError().ShouldBeTrue();
        read.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("not_found");
        download.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await download.Content.ReadAsStringAsync()).ShouldNotContain("relay-host");
        (await arranged.PanelSessionAsync(Api, TestUser.Priya)).RunLog.ShouldBeNull();
    }

    // C8: a hidden run log is a 404 whether or not design review is on, so the gate must not answer first.
    [Test]
    public async Task RunLog_WhenMemberMarksItAsADesignWithReviewOff_ShouldBeNotFoundNotDisabled()
    {
        var (arranged, runLogId, _) = await UploadedAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE project SET design_enabled = false, design_review_enabled = false WHERE id = @id", new { id = arranged.ProjectId });
        }

        using var mark = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/attachments/{runLogId}/design", new DesignMarkRequest(true));

        (await ApiClient.ReadApiErrorAsync(mark, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task RunLog_WhenAdmin_ShouldBeListedReadAndDownloaded()
    {
        var (arranged, runLogId, name) = await UploadedAsync();

        var listed = await ListedAsync(TestUser.Joel, arranged.ItemId);
        var mcpListed = await McpListedAsync(TestUser.Joel, arranged.ItemKey);
        var read = await ReadAsync(TestUser.Joel, arranged.ItemKey, name);
        using var download = await Api.ActingAs(TestUser.Joel).GetAsync($"api/attachments/{runLogId}/content");

        listed.ShouldContain(runLogId);
        mcpListed.ShouldContain(name);
        read.IsToolError().ShouldBeFalse(read.Body);
        read.Structured().GetProperty("name").GetString().ShouldBe(name);
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await download.Content.ReadAsStringAsync()).ShouldBe("relay-host.internal:8443 said no\n");
    }

    [Test]
    public async Task OtherAttachments_WhenMember_ShouldStillBeListed()
    {
        var (arranged, _, _) = await UploadedAsync();
        using var content = new MultipartFormDataContent { { new StringContent("notes"), "file", "notes.txt" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/work-items/{arranged.ItemId}/attachments") { Content = content };
        request.Headers.Add(TestAuthentication.UserHeader, TestUser.Priya.Id.ToString());
        using var added = await Client.SendAsync(request);
        var text = await added.Content.ReadAsStringAsync();
        added.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var notesId = JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid();

        (await ListedAsync(TestUser.Priya, arranged.ItemId)).ShouldBe([notesId]);
    }

    // D10 on /api/downloads/{token}: a link read_attachment minted while the caller was an admin dies with the demotion, though it lives
    // 10 minutes. Mutation: drop the IsHiddenAsync check from AttachmentDownloads.
    [Test]
    public async Task RunLog_WhenTheAdminWhoMintedADownloadLinkIsDemoted_ShouldBeNotFoundThroughIt()
    {
        var (arranged, _, name) = await UploadedAsync();
        var read = await ReadAsync(TestUser.Joel, arranged.ItemKey, name);
        read.IsToolError().ShouldBeFalse(read.Body);
        var path = new Uri(read.Structured().GetProperty("download_url").GetString()!).AbsolutePath;
        using (var asAdmin = await Client.GetAsync(path))
        {
            asAdmin.StatusCode.ShouldBe(HttpStatusCode.OK, "the link works while its user is an admin");
        }

        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            "UPDATE project_member SET role = 'member' WHERE project_id = @projectId AND user_id = @userId", new { projectId = arranged.ProjectId, userId = TestUser.Joel.Id });
        using var demoted = await Client.GetAsync(path);

        demoted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await demoted.Content.ReadAsStringAsync()).ShouldNotContain("relay-host");
    }

    // D10 on the Markdown reader and archive routes: to a member the run log is not there (404, not 400 not-markdown), and a member can't
    // archive it by id. Mutation: drop the IsHiddenAsync check from MarkdownView, or from AttachmentEndpoints.ArchiveAsync.
    [Test]
    public async Task RunLog_WhenMemberOpensItAsMarkdownOrArchivesIt_ShouldBeNotFoundAndStayLive()
    {
        var (arranged, runLogId, _) = await UploadedAsync();

        using var markdown = await Api.ActingAs(TestUser.Priya).GetAsync($"api/attachments/{runLogId}/markdown");
        using var archive = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/attachments/{runLogId}/archive");

        (await ApiClient.ReadApiErrorAsync(markdown, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(archive, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        await ShouldStillBeTheRunLogAsync(arranged, runLogId);
    }

    // D10 in the next session's context: the `created` body lists the item's attachments to the agent, which may run for a member, so an
    // earlier session's run log is left out. Mutation: drop the run-log filter from AgentContextLoader's attachment query.
    [Test]
    public async Task NextSession_WhenAnEarlierSessionLeftARunLog_ShouldNotListItInTheCreatedBody()
    {
        var (arranged, runLogId, name) = await UploadedAsync();
        using var content = new MultipartFormDataContent { { new StringContent("notes"), "file", "notes.txt" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/work-items/{arranged.ItemId}/attachments") { Content = content };
        request.Headers.Add(TestAuthentication.UserHeader, TestUser.Priya.Id.ToString());
        using var added = await Client.SendAsync(request);
        added.StatusCode.ShouldBe(HttpStatusCode.OK, await added.Content.ReadAsStringAsync());

        using var started = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/work-items/{arranged.ItemId}/agent-session");
        started.IsSuccessStatusCode.ShouldBeTrue(await started.Content.ReadAsStringAsync());

        await using var database = await OpenDatabaseAsync();
        var body = (await AgentDispatchArrange.DeliveriesAsync(database, arranged.ItemId)).Single(d => d.Action == "created" && d.SessionId != arranged.SessionId).Body;
        body.ShouldContain("notes.txt", Case.Sensitive, "the item's other attachments are still listed");
        body.ShouldNotContain(name, Case.Sensitive);
        body.ShouldNotContain(runLogId.ToString(), Case.Sensitive);
    }

    // The run log's name is fixed and session ids are visible to members, so an upload of that name must not archive it. Mutation: remove the guard.
    [Test]
    public async Task RunLog_WhenAMemberUploadsItsNameOverTheApi_ShouldBeRefusedAndStayLive()
    {
        var (arranged, runLogId, name) = await UploadedAsync();
        using var content = new MultipartFormDataContent { { new StringContent("forged"), "file", name } };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/work-items/{arranged.ItemId}/attachments") { Content = content };
        request.Headers.Add(TestAuthentication.UserHeader, TestUser.Priya.Id.ToString());

        using var added = await Client.SendAsync(request);

        var error = await ApiClient.ReadApiErrorAsync(added, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldBe("That name is reserved for an agent run log.");
        await ShouldStillBeTheRunLogAsync(arranged, runLogId);
    }

    // Mutation: remove the guard.
    [Test]
    public async Task RunLog_WhenAMemberAttachesItsNameOverMcp_ShouldBeRefusedAndStayLive()
    {
        var (arranged, runLogId, name) = await UploadedAsync();

        var reply = await CallToolAsync(
            await TokenAsync(TestUser.Priya, ReadWrite), "attach_file",
            $$"""{"feature":"{{arranged.ItemKey}}","name":"{{name}}","content_type":"text/plain","base64":"Zm9yZ2Vk"}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("validation");
        error.GetProperty("message").GetString().ShouldBe("That name is reserved for an agent run log.");
        await ShouldStillBeTheRunLogAsync(arranged, runLogId);
    }

    private async Task ShouldStillBeTheRunLogAsync(AgentRunLogArrange arranged, Guid runLogId)
    {
        (await arranged.PanelSessionAsync(Api, TestUser.Joel)).RunLog.ShouldNotBeNull().AttachmentId.ShouldBe(runLogId);
        using var download = await Api.ActingAs(TestUser.Joel).GetAsync($"api/attachments/{runLogId}/content");
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await download.Content.ReadAsStringAsync()).ShouldBe("relay-host.internal:8443 said no\n");
    }

    // Mutation: log the upload URL at Information when the session starts.
    [Test]
    public async Task Token_ShouldReachNoLogTraceUsageEventPanelOrWorkItemRead()
    {
        var (arranged, _, _) = await UploadedAsync();
        var leak = new SecretLeakAssert(arranged.Token, arranged.Url);

        using var panel = await Api.ActingAs(TestUser.Joel).GetAsync($"api/work-items/{arranged.ItemId}/agent-sessions");
        var panelJson = await panel.Content.ReadAsStringAsync();
        var workItem = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_work_item", $$"""{"key":"{{arranged.ItemKey}}"}""");

        panel.StatusCode.ShouldBe(HttpStatusCode.OK);
        workItem.IsToolError().ShouldBeFalse();
        _logs.Events.ShouldNotBeEmpty("the recorder stands in for the host's logger");
        leak.NotInLogs(_logs);
        lock (_spanAttributes)
        {
            _spanAttributes.ShouldContain(attribute => attribute.Contains("/api/uploads/agent-log", StringComparison.Ordinal), "the listener saw the upload span");
            leak.NotInTraceAttributes(_spanAttributes);
        }

        leak.NotInUsageEvents(((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events);
        leak.NotInJson(panelJson);
        leak.NotInMcpResult(workItem.Json());
    }
}
