using System.Net;
using Dapper;
using Npgsql;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.Contracts;
using ShipLean.TestSupport.Fixtures;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.TestSupport.Retros;

namespace ShipLean.WebApi.Tests.Demos;

// K6's button, and its races against the button and the MCP tool, on the real REST and MCP paths. The sprint data and the prompt are doubles
// (the prompt is only the upload link), so the delivered body shows which link the session carries.
[TestFixture]
public class SprintDemoRunsTests : McpFixture
{
    private readonly UploadUrlPrompt _prompt = new();
    private TeeProjectEvents? _events;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        DemoRunCalls.UseNamedDataAndUrlPrompt(services, _prompt);
        DemoRunCalls.UseRecordedEvents(services, tee => _events = tee);
    };

    private async Task<bool> UsableAsync(string token)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.Demo, token) is not null;
    }

    private static async Task<ApiError> ErrorOfAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            return await ShipLean.TestSupport.Fixtures.ApiClient.ReadApiErrorAsync(response, status);
        }
    }

    [Test]
    public async Task SavedAnalysis_WhenInserted_ShouldBeReadBackBySprint()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, closed: false);
        // Whole seconds, so the database gives back the same value.
        var createdAt = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds()).AddDays(-3);

        await SavedAnalysis.InsertAsync(database, project.Id, sprintId, SeedIds.Users.Joel, createdAt);

        var saved = await database.QuerySingleAsync<(string Scope, Guid ProjectId, Guid By, DateTimeOffset At, DateTimeOffset? Archived)>(
            "SELECT scope_kind AS scope, project_id AS projectId, created_by_user_id AS by, created_at AS at, archived_at AS archived FROM retro_analysis WHERE sprint_id = @sprintId",
            new { sprintId });
        saved.ShouldBe(("sprint", project.Id, SeedIds.Users.Joel, createdAt, null));
    }

    [Test]
    public async Task Button_WhenClosedAndAgentReady_ShouldCreateBauAndStartSession()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, name) = await DemoRunCalls.ArrangeAsync(database, Api);

        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        var item = await database.QuerySingleAsync<(string Type, Guid? SprintId, string Title)>("SELECT type, sprint_id, title FROM work_item WHERE id = @itemId", new { itemId });
        item.ShouldBe(("bau", null, $"{name} demo"));
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem().State.ShouldBe("submitted");
        var body = await DemoRunCalls.DeliveredBodyAsync(database, itemId);
        body.ShouldContain("/api/uploads/demo?token=");
        (await UsableAsync(DemoRunArrange.TokenIn(body))).ShouldBeTrue();
        (await database.QuerySingleAsync<(string? Via, Guid? By)>("SELECT demo_requested_via AS via, demo_requested_by AS by FROM sprint WHERE id = @sprintId", new { sprintId }))
            .ShouldBe(("button", SeedIds.Users.Joel));
    }

    [Test]
    public async Task Button_WhenRetried_ShouldReuseTheSameItem()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        using var first = await DemoRunCalls.ButtonAsync(Api, sprintId);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        await DemoRunCalls.EndSessionsAsync(database, itemId);

        using var second = await DemoRunCalls.ButtonAsync(Api, sprintId);

        second.StatusCode.ShouldBe(HttpStatusCode.OK, await second.Content.ReadAsStringAsync());
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBe(itemId);
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM work_item WHERE project_id = (SELECT project_id FROM sprint WHERE id = @sprintId) AND type = 'bau'", new { sprintId })).ShouldBe(1);
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).Count.ShouldBe(2);
    }

    [Test]
    public async Task Button_WhenLiveSession_ShouldConflictAndKeepTheUploadLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        using var first = await DemoRunCalls.ButtonAsync(Api, sprintId);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        var token = DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId));

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.Conflict);

        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        (await UsableAsync(token)).ShouldBeTrue();
        (await DemoRunCalls.TokensAsync(database, itemId)).ShouldBe(1);
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Button_WhenNoConnection_ShouldBeValidationNamingIt()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: false);
        var sprintId = await DemoRunArrange.NewSprintAsync(database, arranged.Project.Id);
        await database.ExecuteAsync("UPDATE sprint SET rollover_status = 'decided' WHERE id = @sprintId", new { sprintId });
        await SavedAnalysis.InsertAsync(database, arranged.Project.Id, sprintId, SeedIds.Users.Joel, TimeProvider.System.GetUtcNow());

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.BadRequest);

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldContain("agent connection");
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
    }

    [Test]
    public async Task Button_WhenNoRepository_ShouldBeValidationNamingIt()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), repository: false);
        var sprintId = await DemoRunArrange.NewSprintAsync(database, arranged.Project.Id);
        await database.ExecuteAsync("UPDATE sprint SET rollover_status = 'decided' WHERE id = @sprintId", new { sprintId });
        await SavedAnalysis.InsertAsync(database, arranged.Project.Id, sprintId, SeedIds.Users.Joel, TimeProvider.System.GetUtcNow());

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.BadRequest);

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldContain("repository");
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
    }

    [Test]
    public async Task Button_WhenSprintNotClosed_ShouldBeValidation()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, closed: false);
        await SavedAnalysis.InsertAsync(database, project.Id, sprintId, SeedIds.Users.Joel, TimeProvider.System.GetUtcNow());

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.BadRequest);

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldContain("Close the sprint");
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT demo_requested_at FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBeNull();
    }

    [Test]
    public async Task Retry_ShouldKillTheOldUploadLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, name) = await DemoRunCalls.ArrangeAsync(database, Api);
        var agent = await TokenAsync(TestUser.Joel, ReadWrite);
        var handed = await CallToolAsync(agent, "create_sprint_demo", DemoRunCalls.ToolArguments(project.Key, name));
        handed.IsToolError().ShouldBeFalse(handed.Body);
        var oldToken = DemoRunArrange.TokenIn(handed.Structured().GetProperty("upload_url").GetString()!);
        (await UsableAsync(oldToken)).ShouldBeTrue();

        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        (await UsableAsync(oldToken)).ShouldBeFalse();
        (await UsableAsync(DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId)))).ShouldBeTrue();
        (await DemoRunCalls.LiveTokensAsync(database, itemId)).ShouldBe(1);
    }

    [Test]
    public async Task CommonSprintRead_ShouldCarryNoDemoFields()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        using var made = await DemoRunCalls.ButtonAsync(Api, sprintId);
        made.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        var request = await database.QuerySingleAsync<(string? Via, Guid? By, DateTimeOffset? At, DateTimeOffset? Expires)>(
            "SELECT demo_requested_via AS via, demo_requested_by AS by, demo_requested_at AS at, demo_upload_expires_at AS expires FROM sprint WHERE id = @sprintId", new { sprintId });
        (request.Via, request.By).ShouldBe(("button", SeedIds.Users.Joel));
        request.At.ShouldNotBeNull();
        request.Expires.ShouldNotBeNull();
        var joel = Api.ActingAs(TestUser.Joel);

        foreach (var path in new[] { $"api/sprints/{sprintId}/rollover", $"api/sprints/{sprintId}/metrics", $"api/sprints/{sprintId}/capacity" })
        {
            using var read = await joel.GetAsync(path);
            var text = await read.Content.ReadAsStringAsync();
            read.StatusCode.ShouldBe(HttpStatusCode.OK, $"{path}: {text}");
            text.ShouldNotContain("demo", Case.Insensitive, path);
        }
    }

    [Test]
    public async Task DemoWrite_ShouldPublishSprintDemoChangedNotSprintChanged()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);

        using var made = await DemoRunCalls.ButtonAsync(Api, sprintId);
        made.StatusCode.ShouldBe(HttpStatusCode.OK);

        var published = _events.ShouldNotBeNull().Published.Where(e => e.ProjectId == project.Id).ToList();
        published.OfType<SprintDemoChanged>().ShouldHaveSingleItem().SprintId.ShouldBe(sprintId);
        published.OfType<SprintChanged>().ShouldBeEmpty();
    }

    [Test]
    public async Task Button_WhenSprintArchived_ShouldBeNotFoundAndChangeNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        await database.ExecuteAsync("UPDATE sprint SET archived_at = now() WHERE id = @sprintId", new { sprintId });

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.NotFound);

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM work_item WHERE project_id = @projectId AND type = 'bau'", new { projectId = project.Id })).ShouldBe(0);
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @projectId", new { projectId = project.Id })).ShouldBe(0);
    }

    [Test]
    [CancelAfter(120_000)]
    public async Task Race_ButtonAgainstButton_ShouldStartOneSessionWithAUsableUrlAndIssueOneToken()
    {
        await using var database = await OpenDatabaseAsync();
        for (var round = 0; round < 3; round++)
        {
            var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
            var barrier = new TaskCompletionSource();
            var racers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await barrier.Task;
                return await DemoRunCalls.ButtonAsync(Api, sprintId);
            })).ToList();
            barrier.SetResult();
            var responses = await Task.WhenAll(racers);

            var won = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
            var lost = responses.Count(DemoRunCalls.IsConflict);
            responses.ToList().ForEach(r => r.Dispose());
            (won, lost).ShouldBe((1, 3));
            var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
            (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
            (await UsableAsync(DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId)))).ShouldBeTrue();
            (await DemoRunCalls.TokensAsync(database, itemId)).ShouldBe(1);
        }
    }

    [Test]
    [CancelAfter(120_000)]
    public async Task Race_ButtonAgainstMcp_ShouldLeaveOneSessionAUsableUrlAndNoStrayToken()
    {
        await using var database = await OpenDatabaseAsync();
        var agent = await TokenAsync(TestUser.Joel, ReadWrite);
        for (var round = 0; round < 4; round++)
        {
            var (project, sprintId, name) = await DemoRunCalls.ArrangeAsync(database, Api);
            var barrier = new TaskCompletionSource();
            var button = Task.Run(async () =>
            {
                await barrier.Task;
                return await DemoRunCalls.ButtonAsync(Api, sprintId);
            });
            var mcp = Task.Run(async () =>
            {
                await barrier.Task;
                return await CallToolAsync(agent, "create_sprint_demo", DemoRunCalls.ToolArguments(project.Key, name));
            });
            barrier.SetResult();
            using var pressed = await button;
            var called = await mcp;

            pressed.StatusCode.ShouldBe(HttpStatusCode.OK, await pressed.Content.ReadAsStringAsync());
            var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
            (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
            var sessionToken = DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId));
            (await UsableAsync(sessionToken)).ShouldBeTrue();
            (await DemoRunCalls.LiveTokensAsync(database, itemId)).ShouldBe(1);
            if (called.IsToolError())
            {
                called.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Conflict);
            }
            else
            {
                (await UsableAsync(DemoRunArrange.TokenIn(called.Structured().GetProperty("upload_url").GetString()!))).ShouldBeFalse();
            }
        }
    }

    [Test]
    [CancelAfter(120_000)]
    public async Task Race_McpAgainstMcp_ShouldLeaveOneUsableUrl()
    {
        await using var database = await OpenDatabaseAsync();
        var agent = await TokenAsync(TestUser.Joel, ReadWrite);
        for (var round = 0; round < 3; round++)
        {
            var (project, sprintId, name) = await DemoRunCalls.ArrangeAsync(database, Api, agent: false, closed: false);
            await SavedAnalysis.InsertAsync(database, project.Id, sprintId, SeedIds.Users.Joel, TimeProvider.System.GetUtcNow());
            var barrier = new TaskCompletionSource();
            var racers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await barrier.Task;
                return await CallToolAsync(agent, "create_sprint_demo", DemoRunCalls.ToolArguments(project.Key, name));
            })).ToList();
            barrier.SetResult();
            var replies = await Task.WhenAll(racers);

            replies.ShouldAllBe(reply => !reply.IsToolError());
            var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
            (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
            (await DemoRunCalls.LiveTokensAsync(database, itemId)).ShouldBe(1);
            var usable = 0;
            foreach (var reply in replies)
            {
                usable += await UsableAsync(DemoRunArrange.TokenIn(reply.Structured().GetProperty("upload_url").GetString()!)) ? 1 : 0;
            }

            usable.ShouldBe(1);
        }
    }

    private static async Task<(string? Via, Guid? By, bool Waits, string? Message)> HeldRequestAsync(NpgsqlConnection database, Guid sprintId)
        => await database.QuerySingleAsync<(string? Via, Guid? By, bool Waits, string? Message)>(
            "SELECT demo_requested_via AS via, demo_requested_by AS by, demo_waits_for_analysis AS waits, demo_blocked_message AS message FROM sprint WHERE id = @sprintId", new { sprintId });

    [Test]
    public async Task Button_WhenTheAnalysisIsMissing_ShouldRecordTheRequestAndWait()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);

        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        body.ShouldContain("Waiting for this sprint");
        (await HeldRequestAsync(database, sprintId)).ShouldBe(("button", SeedIds.Users.Joel, true, SprintDemoGate.WaitingMessage));
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT demo_requested_at FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldNotBeNull();
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM work_item WHERE project_id = @projectId AND type = 'bau'", new { projectId = project.Id })).ShouldBe(0);
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @projectId", new { projectId = project.Id })).ShouldBe(0);
    }

    [Test]
    public async Task Button_WhenNoAgentIsConnected_ShouldRefuseAsBefore()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, agent: false, analysed: false);

        var error = await ErrorOfAsync(await DemoRunCalls.ButtonAsync(Api, sprintId), HttpStatusCode.BadRequest);

        error.Error.ShouldContain("agent connection");
        (await HeldRequestAsync(database, sprintId)).ShouldBe((null, null, false, null));
    }

    private static async Task<string> SetBaseUrlAsync(NpgsqlConnection database, string baseUrl)
    {
        var original = await database.ExecuteScalarAsync<string>("SELECT base_url FROM instance_settings") ?? string.Empty;
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = @baseUrl", new { baseUrl });
        return original;
    }

    // The button with a Host header of the caller's choosing.
    private async Task<HttpResponseMessage> ButtonWithHostAsync(Guid sprintId, string host)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/sprints/{sprintId}/demo");
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, TestUser.Joel.Id.ToString());
        request.Headers.Host = host;
        return await Api.Http.SendAsync(request);
    }

    [Test]
    public async Task Button_WhenBaseUrlBlankAndHostForged_ShouldRefuseAndIssueNoTokenOrDemoRequest()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        var original = await SetBaseUrlAsync(database, "");
        try
        {
            var error = await ErrorOfAsync(await ButtonWithHostAsync(sprintId, "attacker.example"), HttpStatusCode.BadRequest);

            error.Error.ShouldContain("base URL");
            (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
            (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM transfer_token t JOIN work_item w ON w.id = t.work_item_id WHERE w.project_id = @projectId AND t.kind = 'demo'", new { projectId = project.Id })).ShouldBe(0);
            (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @projectId", new { projectId = project.Id })).ShouldBe(0);
            (await database.QuerySingleAsync<(DateTimeOffset? At, string? Via)>("SELECT demo_requested_at AS at, demo_requested_via AS via FROM sprint WHERE id = @sprintId", new { sprintId }))
                .ShouldBe((null, null));
        }
        finally
        {
            await SetBaseUrlAsync(database, original);
        }
    }

    [Test]
    public async Task Button_WhenBaseUrlSetAndHostForged_ShouldBuildTheUploadUrlFromBaseUrl()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        var original = await SetBaseUrlAsync(database, "https://ship.example.test/");
        try
        {
            using var response = await ButtonWithHostAsync(sprintId, "attacker.example");

            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
            var body = await DemoRunCalls.DeliveredBodyAsync(database, itemId);
            body.ShouldContain("https://ship.example.test/api/uploads/demo?token=");
            body.ShouldNotContain("attacker.example");
        }
        finally
        {
            await SetBaseUrlAsync(database, original);
        }
    }
}
