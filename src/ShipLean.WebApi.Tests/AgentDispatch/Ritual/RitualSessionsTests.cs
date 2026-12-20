using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Ritual;

// C6: a ritual's agent session on the caller's transaction (start) and on its own (reply, stop). The bodies are read from the outbox, which is
// exactly what the delivery loop posts to the relay.
[TestFixture]
public class RitualSessionsTests : ApiFixture
{
    private const string Prompt = "Check this repository for outdated packages.";

    private sealed record Arranged(Guid RitualId, Guid ConnectionId);

    private static async Task<Arranged> ArrangeAsync(NpgsqlConnection database)
    {
        var ritual = await new RitualSeeds(SeedIds.Projects.Ship).WithName("Nightly dependency check").WithPrompt(Prompt).InsertAsync(database);
        return new Arranged(ritual, await AgentSessionSeeds.InsertConnectionAsync(database));
    }

    private static RitualSessionStart StartFor(Arranged arranged, DateTimeOffset? scheduledFor = null) => new(
        arranged.RitualId, Guid.CreateVersion7(), SeedIds.Projects.Ship, "Nightly dependency check", Prompt, scheduledFor, SeedIds.Users.Priya, arranged.ConnectionId,
        "https://github.com/example/repo", "main");

    private async Task<Guid?> StartAsync(NpgsqlTransaction transaction, RitualSessionStart start)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRitualSessions>().StartAsync(transaction, start, CancellationToken.None);
    }

    private async Task<bool> ReplyAsync(Guid sessionId, string text = "3.2 is released.")
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRitualSessions>().ReplyAsync(sessionId, SeedIds.Users.Sam, text, CancellationToken.None);
    }

    private async Task<bool> StopAsync(Guid sessionId)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRitualSessions>().StopAsync(sessionId, SeedIds.Users.Sam, CancellationToken.None);
    }

    private static async Task<List<(int Seq, string Action, string Body)>> DeliveriesAsync(NpgsqlConnection database, Guid sessionId)
        => (await database.QueryAsync<(int Seq, string Action, string Body)>(
            "SELECT seq, action, body::text FROM agent_delivery WHERE session_id = @sessionId ORDER BY seq", new { sessionId })).ToList();

    private static Task<long> CountAsync(NpgsqlConnection database, string table, Guid? ritualId = null)
    {
        var sql = table switch
        {
            "agent_session" => "SELECT count(*) FROM agent_session WHERE ritual_id = @ritualId",
            "agent_delivery" => "SELECT count(*) FROM agent_delivery d JOIN agent_session s ON s.id = d.session_id WHERE s.ritual_id = @ritualId",
            _ => "SELECT count(*) FROM transfer_token",
        };
        return database.ExecuteScalarAsync<long>(sql, new { ritualId });
    }

    [Test]
    public async Task Start_WhenTheRitualHasNoLiveSession_ShouldWriteOneSessionOneDeliveryAndNoTransferToken()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var tokensBefore = await CountAsync(database, "transfer_token");
        var start = StartFor(arranged, TimeProvider.System.GetUtcNow());

        await using var transaction = await database.BeginTransactionAsync();
        var sessionId = (await StartAsync(transaction, start)).ShouldNotBeNull();
        await transaction.CommitAsync();

        var session = await database.QuerySingleAsync<(string Mode, string State, Guid? WorkItemId, Guid? RitualId, Guid CreatedBy, Guid ConnectionId, string RepoUrl)>(
            "SELECT mode, state, work_item_id, ritual_id, created_by, connection_id, repo_url FROM agent_session WHERE id = @sessionId", new { sessionId });
        session.ShouldBe(("ritual", "submitted", null, arranged.RitualId, SeedIds.Users.Priya, arranged.ConnectionId, "https://github.com/example/repo"));
        var delivery = (await DeliveriesAsync(database, sessionId)).ShouldHaveSingleItem();
        (delivery.Seq, delivery.Action).ShouldBe((1, "created"));
        var body = JsonNode.Parse(delivery.Body)!;
        body["shipleanMode"]!.GetValue<string>().ShouldBe("ritual");
        body["guidance"]![0]!["body"]!.GetValue<string>().ShouldBe(Prompt);
        body["shipleanRitual"]!["runId"]!.GetValue<string>().ShouldBe(start.RunId.ToString());
        body["agentSession"]!["id"]!.GetValue<string>().ShouldBe(sessionId.ToString());
        (await CountAsync(database, "transfer_token")).ShouldBe(tokensBefore);
    }

    [TestCase("https://ship.example/", "https://ship.example")]
    [TestCase("https://ship.example", "https://ship.example")]
    [TestCase("   ", "")]
    public async Task Start_ShouldAddressTheRunFromTheInstanceBaseUrl(string baseUrl, string origin)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var original = await database.ExecuteScalarAsync<string>("SELECT base_url FROM instance_settings");
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = @baseUrl", new { baseUrl });
        var start = StartFor(arranged);
        try
        {
            await using var transaction = await database.BeginTransactionAsync();
            var sessionId = (await StartAsync(transaction, start)).ShouldNotBeNull();
            await transaction.CommitAsync();

            var delivery = (await DeliveriesAsync(database, sessionId)).ShouldHaveSingleItem();
            JsonNode.Parse(delivery.Body)!["shipleanRitual"]!["url"]!.GetValue<string>()
                .ShouldBe($"{origin}/p/SHIP/rituals/{arranged.RitualId}?run={start.RunId}");
        }
        finally
        {
            await database.ExecuteAsync("UPDATE instance_settings SET base_url = @original", new { original });
        }
    }

    [Test]
    public async Task Start_WhenTheCallerRollsBack_ShouldLeaveNoSessionAndNoDelivery()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);

        await using (var transaction = await database.BeginTransactionAsync())
        {
            (await StartAsync(transaction, StartFor(arranged))).ShouldNotBeNull();
            await transaction.RollbackAsync();
        }

        (await CountAsync(database, "agent_session", arranged.RitualId)).ShouldBe(0);
        (await CountAsync(database, "agent_delivery", arranged.RitualId)).ShouldBe(0);
    }

    [Test]
    public async Task Start_WhenASessionIsLive_ShouldReturnNullAndLetTheCallerCommitItsOwnRow()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        await using (var first = await database.BeginTransactionAsync())
        {
            (await StartAsync(first, StartFor(arranged))).ShouldNotBeNull();
            await first.CommitAsync();
        }

        await using var second = await database.BeginTransactionAsync();
        var refused = await StartAsync(second, StartFor(arranged));
        await database.ExecuteAsync("UPDATE ritual SET name = 'Renamed by the caller' WHERE id = @id", new { id = arranged.RitualId }, second);
        await second.CommitAsync();

        refused.ShouldBeNull();
        (await database.ExecuteScalarAsync<string>("SELECT name FROM ritual WHERE id = @id", new { id = arranged.RitualId })).ShouldBe("Renamed by the caller");
        (await CountAsync(database, "agent_session", arranged.RitualId)).ShouldBe(1);
        (await CountAsync(database, "agent_delivery", arranged.RitualId)).ShouldBe(1);
    }

    [Test]
    public async Task Reply_WhenTheSessionWaitsForAnAnswer_ShouldQueueOnePromptedDeliveryWithTheText()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, "inputRequired", scheduledFor: TimeProvider.System.GetUtcNow());

        (await ReplyAsync(sessionId, "3.2 is released.")).ShouldBeTrue();

        var delivery = (await DeliveriesAsync(database, sessionId)).ShouldHaveSingleItem();
        delivery.Action.ShouldBe("prompted");
        var body = JsonNode.Parse(delivery.Body)!;
        body["shipleanMode"]!.GetValue<string>().ShouldBe("ritual");
        body["agentSession"]!["status"]!.GetValue<string>().ShouldBe("awaitingInput");
        body["agentActivity"]!["content"]!["body"]!.GetValue<string>().ShouldBe("3.2 is released.");
        body["agentActivity"]!["user"]!["id"]!.GetValue<string>().ShouldBe(SeedIds.Users.Sam.ToString());
        (await database.QuerySingleAsync<(string Type, string Body)>("SELECT type, body FROM agent_activity WHERE session_id = @sessionId", new { sessionId })).ShouldBe(("prompt", "3.2 is released."));
    }

    [TestCase("working")]
    [TestCase("submitted")]
    [TestCase("completed")]
    [TestCase("failed")]
    public async Task Reply_WhenTheSessionIsNotWaiting_ShouldReturnFalseAndQueueNothing(string state)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, state);

        var replied = await ReplyAsync(sessionId);

        replied.ShouldBeFalse();
        (await DeliveriesAsync(database, sessionId)).ShouldBeEmpty();
        (await database.ExecuteScalarAsync<long>("SELECT count(*) FROM agent_activity WHERE session_id = @sessionId", new { sessionId })).ShouldBe(0);
    }

    [Test]
    public async Task Reply_WhenStopWasPressed_ShouldReturnFalse()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, "inputRequired");
        await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @sessionId", new { sessionId });

        var replied = await ReplyAsync(sessionId);

        replied.ShouldBeFalse();
        (await DeliveriesAsync(database, sessionId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Stop_WhenTheSessionWaits_ShouldAskTheAgentToStopAndKeepTheSessionLive()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, "inputRequired");

        (await StopAsync(sessionId)).ShouldBeTrue();

        var delivery = (await DeliveriesAsync(database, sessionId)).ShouldHaveSingleItem();
        delivery.Action.ShouldBe("prompted");
        JsonNode.Parse(delivery.Body)!["agentActivity"]!["signal"]!.GetValue<string>().ShouldBe("stop");
        var session = await database.QuerySingleAsync<(string State, DateTimeOffset? StopRequestedAt)>(
            "SELECT state, stop_requested_at FROM agent_session WHERE id = @sessionId", new { sessionId });
        session.State.ShouldBe("inputRequired");
        session.StopRequestedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task Stop_WhenPressedTwice_ShouldQueueOnlyOneDelivery()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, "working");

        (await StopAsync(sessionId)).ShouldBeTrue();
        (await StopAsync(sessionId)).ShouldBeTrue();

        (await DeliveriesAsync(database, sessionId)).Count.ShouldBe(1);
    }

    [TestCase("completed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    public async Task Stop_WhenTheSessionHasEnded_ShouldReturnFalseAndQueueNothing(string state)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var (_, sessionId) = await RitualSeeds.InsertStartedRunAsync(database, arranged.RitualId, arranged.ConnectionId, state);

        var stopped = await StopAsync(sessionId);

        stopped.ShouldBeFalse();
        (await DeliveriesAsync(database, sessionId)).ShouldBeEmpty();
    }
}
