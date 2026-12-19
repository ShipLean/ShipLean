using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.LinearApi;
using ShipLean.Application.Features.Mcp.Agents;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.AgentDispatch.Design;

// C1a: a design's own agent session (mode design, one live per design) beside the Feature's: how it starts and takes later batches, that it never
// blocks or is touched by the Feature's Start agent, Stop and comments, and that the Feature's session readers do not show it. The `created` and
// `prompted` bodies are read from the outbox, which is exactly what the delivery loop posts to the relay.
[TestFixture]
public class DesignSessionsTests : ApiFixture
{
    private const string Design = "review.html";

    private async Task<(NpgsqlConnection Database, AgentDispatchArrange Arranged, Guid ItemId)> ArrangeAsync()
    {
        var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        return (database, arranged, item.Id);
    }

    private async Task<DesignSessionSent> SendAsync(Guid itemId, string start = "START TEXT", string prompt = "PROMPT TEXT", string design = Design)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDesignSessions>().SendAsync(itemId, design, SeedIds.Users.Joel, start, prompt, CancellationToken.None);
    }

    private async Task EndAsync(Guid itemId)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDesignSessions>().EndAsync(itemId, Design, SeedIds.Users.Joel, CancellationToken.None);
    }

    private async Task<DesignSessionLive?> LiveAsync(Guid itemId, string design = Design)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDesignSessions>().LiveAsync(itemId, design, CancellationToken.None);
    }

    [Test]
    public async Task Send_WhenNoLiveSession_ShouldStartADesignSessionWithTheTextAsGuidance()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;

        var sent = await SendAsync(itemId);

        sent.Started.ShouldBeTrue();
        var session = await database.QuerySingleAsync<(Guid Id, string Mode, string? DesignName, string State)>(
            "SELECT id, mode, design_name, state FROM agent_session WHERE work_item_id = @itemId", new { itemId });
        session.ShouldBe((sent.SessionId, "design", Design, "submitted"));
        var created = AgentDispatchArrange.BodyOf((await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem());
        created["action"]!.GetValue<string>().ShouldBe("created");
        created["shipleanMode"]!.GetValue<string>().ShouldBe("design");
        created["guidance"]![0]!["body"]!.GetValue<string>().ShouldBe("START TEXT");
        created["promptContext"]!.GetValue<string>().ShouldContain("<guidance>START TEXT</guidance>");
        (await LiveAsync(itemId)).ShouldBe(new DesignSessionLive(sent.SessionId, "submitted"));
    }

    [Test]
    public async Task Send_WhenTheSessionWaits_ShouldQueueAPromptOnTheSameSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var first = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'inputRequired' WHERE id = @id", new { id = first.SessionId });

        var second = await SendAsync(itemId, "IGNORED START", "SECOND BATCH");

        second.ShouldBe(new DesignSessionSent(first.SessionId, false));
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @itemId", new { itemId })).ShouldBe(1);
        var deliveries = await AgentDispatchArrange.DeliveriesAsync(database, itemId);
        deliveries.Select(d => (d.SessionId, d.Seq, d.Action)).ShouldBe([(first.SessionId, 1, "created"), (first.SessionId, 2, "prompted")]);
        var prompted = AgentDispatchArrange.BodyOf(deliveries[1]);
        prompted["agentSession"]!["id"]!.GetValue<string>().ShouldBe(first.SessionId.ToString());
        prompted["agentActivity"]!["content"]!["body"]!.GetValue<string>().ShouldBe("SECOND BATCH");
        prompted["agentActivity"]!["signal"].ShouldBeNull();
    }

    [Test]
    public async Task Send_WhenTheProjectHasNoConnection_ShouldThrowTheStartsMessageAndWriteNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api, connection: false);
        var item = await arranged.CreateItemAsync(Api);

        var refused = await Should.ThrowAsync<ApiException>(() => SendAsync(item.Id));

        refused.Message.ShouldBe(AgentStartMessages.For(AgentStartBlock.NoConnection));
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Send_WhenADesignSessionIsLive_ShouldStillLetStartAgentRunOnTheFeature()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);

        using var started = await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session");

        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        var modes = await database.QueryAsync<(Guid Id, string Mode)>("SELECT id, mode FROM agent_session WHERE work_item_id = @itemId", new { itemId });
        modes.Select(m => m.Mode).Order().ShouldBe(["design", "implement"]);
        (await LiveAsync(itemId))!.SessionId.ShouldBe(design.SessionId);
    }

    [Test]
    public async Task Send_WhenTheFeatureHasALiveSession_ShouldStillStartTheDesignSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sent = await SendAsync(itemId);

        sent.Started.ShouldBeTrue();
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @itemId AND state = 'submitted'", new { itemId })).ShouldBe(2);
    }

    [Test]
    public async Task Send_WhenTwoDesignsAreSent_ShouldStartOneSessionEach()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;

        var first = await SendAsync(itemId);
        var second = await SendAsync(itemId, design: "other.html");

        second.Started.ShouldBeTrue();
        second.SessionId.ShouldNotBe(first.SessionId);
    }

    [Test]
    public async Task AgentPanel_WhenADesignSessionWaits_ShouldNotShowItAsTheFeaturesLiveSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'inputRequired' WHERE id = @id", new { id = design.SessionId });

        using var response = await Api.GetAsync($"api/work-items/{itemId}/agent-sessions");

        var panel = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        panel["sessions"]!.AsArray().ShouldBeEmpty();
        panel["availability"]!["canStart"]!.GetValue<bool>().ShouldBeTrue();
    }

    [Test]
    public async Task SessionReaders_WhenOnlyADesignSessionExists_ShouldNotReadIt()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });

        (await Host.Services.GetRequiredService<AgentSessionMcpReads>().NewestAsync(itemId, 5, CancellationToken.None)).ShouldBeEmpty();
        (await Host.Services.GetRequiredService<AgentSessionDetailReader>().ReadAsync(itemId, key!, null, null, 10, CancellationToken.None)).ShouldBeNull();
        (await Host.Services.GetRequiredService<AgentSessionDetailReader>().ReadAsync(itemId, key!, design.SessionId, null, 10, CancellationToken.None)).ShouldBeNull();
        var linear = Host.Services.GetRequiredService<LinearReads>();
        (await linear.FindLatestSessionAsync(arranged.ConnectionId!.Value, itemId, CancellationToken.None)).ShouldBeNull();
        (await linear.FindSessionAsync(arranged.ConnectionId.Value, design.SessionId, CancellationToken.None)).ShouldBeNull();
        (await linear.RepositoryAsync(arranged.ConnectionId.Value, itemId.ToString(), design.SessionId, CancellationToken.None)).Found.ShouldBeFalse();
    }

    [Test]
    public async Task SessionReaders_WhenADesignSessionIsNewerThanTheFeaturesOwn_ShouldStillReadTheFeaturesOwn()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var own = (await AgentDispatchArrange.SessionsAsync(database, itemId)).Single().Id;
        await SendAsync(itemId);
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });

        (await Host.Services.GetRequiredService<AgentSessionMcpReads>().NewestAsync(itemId, 5, CancellationToken.None)).Select(s => s.Id).ShouldBe([own]);
        (await Host.Services.GetRequiredService<AgentSessionDetailReader>().ReadAsync(itemId, key!, null, null, 10, CancellationToken.None))!.Session.Id.ShouldBe(own);
        (await Host.Services.GetRequiredService<LinearReads>().FindLatestSessionAsync(arranged.ConnectionId!.Value, itemId, CancellationToken.None))!.Id.ShouldBe(own);
    }

    [Test]
    public async Task Stop_OnTheFeature_ShouldNotStopADesignSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);

        using var response = await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session/stop");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT stop_requested_at FROM agent_session WHERE id = @id", new { id = design.SessionId })).ShouldBeNull();
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem().Action.ShouldBe("created");
    }

    [Test]
    public async Task Stop_OnTheFeatureWithItsOwnSession_ShouldLeaveTheDesignSessionAlone()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session/stop")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT stop_requested_at FROM agent_session WHERE id = @id", new { id = design.SessionId })).ShouldBeNull();
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_delivery WHERE session_id = @id", new { id = design.SessionId })).ShouldBe(1);
    }

    [Test]
    public async Task Comment_WhenAPersonCommentsOnTheFeature_ShouldNotPromptTheDesignSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);

        using var response = await Api.PostJsonAsync($"api/work-items/{itemId}/comments", new { body = "Please change the footer" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem().SessionId.ShouldBe(design.SessionId);
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_activity WHERE session_id = @id", new { id = design.SessionId })).ShouldBe(0);
    }

    [Test]
    public async Task End_ShouldStopTheDesignSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);

        await EndAsync(itemId);

        var deliveries = await AgentDispatchArrange.DeliveriesAsync(database, itemId);
        deliveries.Select(d => (d.SessionId, d.Seq, d.Action)).ShouldBe([(design.SessionId, 1, "created"), (design.SessionId, 2, "prompted")]);
        AgentDispatchArrange.BodyOf(deliveries[1])["agentActivity"]!["signal"]!.GetValue<string>().ShouldBe("stop");
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT stop_requested_at FROM agent_session WHERE id = @id", new { id = design.SessionId })).ShouldNotBeNull();
    }

    [Test]
    public async Task End_WhenTheFeatureHasItsOwnSession_ShouldStopOnlyTheDesignSession()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var own = (await AgentDispatchArrange.SessionsAsync(database, itemId)).Single().Id;
        await SendAsync(itemId);

        await EndAsync(itemId);

        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT stop_requested_at FROM agent_session WHERE id = @id", new { id = own })).ShouldBeNull();
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @itemId AND stop_requested_at IS NOT NULL", new { itemId })).ShouldBe(1);
    }

    [Test]
    public async Task End_WhenNothingIsLive_ShouldChangeNothing()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;

        await EndAsync(itemId);

        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Report_WhenAStaleDesignSessionRevivesBesideTheFeaturesLiveSession_ShouldRevive()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'stale' WHERE id = @id", new { id = design.SessionId });
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await ReportAsync(arranged, design.SessionId, "elicitation", "Ready for the next batch.");

        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = design.SessionId })).ShouldBe("inputRequired");
    }

    [Test]
    public async Task Report_WhenAStaleDesignSessionHasANewerLiveOneForTheSameDesign_ShouldStayStale()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var old = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'stale' WHERE id = @id", new { id = old.SessionId });
        var newer = await SendAsync(itemId);

        await ReportAsync(arranged, old.SessionId, "elicitation", "Ready for the next batch.");

        newer.Started.ShouldBeTrue();
        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = old.SessionId })).ShouldBe("stale");
    }

    [Test]
    public async Task End_ThenSend_ShouldStartAFreshSessionAndLeaveTheStoppingOneAlone()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var old = await SendAsync(itemId);
        await EndAsync(itemId);

        (await LiveAsync(itemId)).ShouldBeNull();
        var fresh = await SendAsync(itemId, "FRESH START", "FRESH PROMPT");

        fresh.Started.ShouldBeTrue();
        fresh.SessionId.ShouldNotBe(old.SessionId);
        var deliveries = await AgentDispatchArrange.DeliveriesAsync(database, itemId);
        deliveries.Where(d => d.SessionId == old.SessionId).Select(d => (d.Seq, d.Action)).ShouldBe([(1, "created"), (2, "prompted")]); // created, then the stop: no batch
        deliveries.Where(d => d.SessionId == fresh.SessionId).Select(d => d.Action).ShouldBe(["created"]);
        (await LiveAsync(itemId)).ShouldBe(new DesignSessionLive(fresh.SessionId, "submitted"));

        // The old session still ends the way a stop ends: its response is canceled.
        await ReportAsync(arranged, old.SessionId, "response", "stopped");
        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = old.SessionId })).ShouldBe("canceled");
        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = fresh.SessionId })).ShouldBe("submitted");
    }

    [Test]
    public async Task PromptDesign_WhenStopWasRequested_ShouldNotQueue()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @id", new { id = design.SessionId });

        await using var scope = Host.Services.CreateAsyncScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<AgentPrompter>().PromptDesignAsync(itemId, design.SessionId, SeedIds.Users.Joel, "LATE BATCH", CancellationToken.None);

        outcome.ShouldBe(AgentPromptOutcome.NoLiveSession);
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task PromptDesign_WhenTheSessionEnded_ShouldNotQueue()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var design = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed' WHERE id = @id", new { id = design.SessionId });

        await using var scope = Host.Services.CreateAsyncScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<AgentPrompter>().PromptDesignAsync(itemId, design.SessionId, SeedIds.Users.Joel, "LATE BATCH", CancellationToken.None);

        outcome.ShouldBe(AgentPromptOutcome.NoLiveSession);
    }

    [Test]
    public async Task Send_WhenTwoSendsRace_ShouldStartOneSessionAndPromptIt()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;

        var sent = await Task.WhenAll(SendAsync(itemId, "START A", "PROMPT A"), SendAsync(itemId, "START B", "PROMPT B"));

        sent.Count(s => s.Started).ShouldBe(1);
        sent[0].SessionId.ShouldBe(sent[1].SessionId);
        var deliveries = await AgentDispatchArrange.DeliveriesAsync(database, itemId);
        deliveries.Select(d => (d.SessionId, d.Seq, d.Action)).ShouldBe([(sent[0].SessionId, 1, "created"), (sent[0].SessionId, 2, "prompted")]);
    }

    [Test]
    public async Task Send_WhenTheSessionEndsBetweenTheReadAndTheQueue_ShouldStartAFreshOne()
    {
        var (database, _, itemId) = await ArrangeAsync();
        await using var _d = database;
        var old = await SendAsync(itemId);

        // Hold the session's row so the sender's queue step waits on it after LiveAsync has seen the session live, then end the session under it.
        await using var holder = await OpenDatabaseAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await holder.ExecuteAsync("SELECT 1 FROM agent_session WHERE id = @id FOR UPDATE", new { id = old.SessionId }, transaction);
        var racing = SendAsync(itemId, "FRESH START", "RACING PROMPT");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (await database.ExecuteScalarAsync<int>(
                   "SELECT count(*)::int FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE '%FROM agent_session WHERE id%FOR UPDATE%'") == 0)
        {
            timeout.IsCancellationRequested.ShouldBeFalse("The queue step never waited on the session row.");
            await Task.Yield();
        }

        await holder.ExecuteAsync("UPDATE agent_session SET state = 'completed' WHERE id = @id", new { id = old.SessionId }, transaction);
        await transaction.CommitAsync();
        var sent = await racing;

        sent.Started.ShouldBeTrue();
        sent.SessionId.ShouldNotBe(old.SessionId);
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).Where(d => d.SessionId == old.SessionId).Select(d => d.Action).ShouldBe(["created"]);
    }

    [Test]
    public async Task Report_WhenTheFeaturesOwnStaleSessionRevivesBesideAWaitingDesignSession_ShouldRevive()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var own = (await AgentDispatchArrange.SessionsAsync(database, itemId)).Single().Id;
        var design = await SendAsync(itemId);
        await database.ExecuteAsync("UPDATE agent_session SET state = 'inputRequired' WHERE id = @id", new { id = design.SessionId });
        await database.ExecuteAsync("UPDATE agent_session SET state = 'stale' WHERE id = @id", new { id = own });

        await ReportAsync(arranged, own, "elicitation", "Back.");

        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = own })).ShouldBe("inputRequired");
        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = design.SessionId })).ShouldBe("inputRequired");
    }

    [Test]
    public async Task Report_WhenAnotherDesignHasALiveSession_ShouldStillReviveAStaleDesignSession()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var b = await SendAsync(itemId, design: "b.html");
        await database.ExecuteAsync("UPDATE agent_session SET state = 'stale' WHERE id = @id", new { id = b.SessionId });
        await SendAsync(itemId, design: "a.html");

        await ReportAsync(arranged, b.SessionId, "elicitation", "Back.");

        (await database.ExecuteScalarAsync<string>("SELECT state FROM agent_session WHERE id = @id", new { id = b.SessionId })).ShouldBe("inputRequired");
    }

    [Test]
    public async Task Finish_WhenADesignSessionEnds_ShouldNotTrackAgentSessionFinishedButTheFeaturesOwnDoes()
    {
        var (database, arranged, itemId) = await ArrangeAsync();
        await using var _d = database;
        var recorder = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        (await Api.PostJsonAsync($"api/work-items/{itemId}/agent-session")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var own = (await AgentDispatchArrange.SessionsAsync(database, itemId)).Single().Id;
        var design = await SendAsync(itemId);
        await EndAsync(itemId);
        recorder.Clear();

        await ReportAsync(arranged, design.SessionId, "response", "stopped");
        recorder.Events.ShouldNotContain(e => e.Name == UsageEventNames.AgentSessionFinished);

        await ReportAsync(arranged, own, "response", "done");
        recorder.Events.Count(e => e.Name == UsageEventNames.AgentSessionFinished).ShouldBe(1);
    }

    private async Task ReportAsync(AgentDispatchArrange arranged, Guid sessionId, string type, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(arranged.ConnectionId!.Value, "Relay"),
            new AgentActivityCreate(sessionId, type, body, null, null, null, false, null, null));
    }
}
