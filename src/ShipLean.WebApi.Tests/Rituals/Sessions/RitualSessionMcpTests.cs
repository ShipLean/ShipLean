using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Rituals.Sessions;

// get_agent_session on a ritual's session, over /mcp. Joel is an admin of SHIP and Priya a member; Joel is not in PART.
[TestFixture]
public class RitualSessionMcpTests : McpFixture
{
    private const string RitualName = "Weekly dependency check";
    private const string Detail = "relay-host.internal:8443 refused the connection";

    protected override bool WithProbeTools => false;

    private async Task<McpReply> CallAsync(TestUser user, string arguments)
        => await CallToolAsync(await TokenAsync(user, ReadOnly), "get_agent_session", arguments);

    private static async Task<(Guid Ritual, Guid Run, Guid Session)> ArrangeAsync(NpgsqlConnection database, Guid project, string state = "completed", string? endReason = null)
    {
        var ritual = await new RitualSeeds(project).WithName(RitualName).InsertAsync(database);
        var relay = await AgentSessionSeeds.InsertConnectionAsync(database);
        var (run, session) = await RitualSeeds.InsertStartedRunAsync(database, ritual, relay, state);
        if (endReason is not null)
        {
            await database.ExecuteAsync("UPDATE agent_session SET end_reason = @endReason, end_detail = @Detail WHERE id = @session", new { endReason, Detail, session });
            var delivery = await AgentDeliveryAttemptRows.InsertDeliveryAsync(database, session);
            await AgentDeliveryAttemptRows.InsertAsync(
                database, new AgentDeliveryAttemptCreate(delivery, relay, 1, TimeProvider.System.GetUtcNow().AddMinutes(-2), 503, null, 800, null));
        }

        return (ritual, run, session);
    }

    [Test]
    public async Task GetAgentSession_WhenAMemberReadsARitualSessionById_ShouldAnswerWithTheRitualAndTheRunsAddress()
    {
        await using var database = await OpenDatabaseAsync();
        var (ritual, run, session) = await ArrangeAsync(database, SeedIds.Projects.Ship);
        await database.ExecuteAsync(
            "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (gen_random_uuid(), @session, 'response', 'Nothing is outdated.', now())", new { session });

        var reply = await CallAsync(TestUser.Priya, $$"""{"session":"{{session}}"}""");

        var body = reply.Structured();
        body.GetProperty("project").GetString().ShouldBe("SHIP");
        body.GetProperty("open_url").GetString().ShouldEndWith($"/p/SHIP/rituals/{ritual}?run={run}");
        var seen = body.GetProperty("session");
        seen.GetProperty("id").GetGuid().ShouldBe(session);
        seen.GetProperty("ritual").GetString().ShouldBe(RitualName);
        seen.TryGetProperty("item", out _).ShouldBeFalse("item is null for a ritual's session, so it is left out");
        body.GetProperty("activities").EnumerateArray().Single().GetProperty("body").GetString().ShouldBe("Nothing is outdated.");
    }

    [Test]
    public async Task GetAgentSession_WhenTheSessionBelongsToAnItem_ShouldHaveNoRitual()
    {
        await using var database = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").InsertAsync(database);
        var session = await new AgentSessionSeeds(item, await AgentSessionSeeds.InsertConnectionAsync(database)).InsertAsync(database);

        var reply = await CallAsync(TestUser.Priya, $$"""{"session":"{{session}}"}""");

        var seen = reply.Structured().GetProperty("session");
        seen.TryGetProperty("ritual", out _).ShouldBeFalse();
        seen.GetProperty("item").GetString().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task GetAgentSession_WhenAnOutsiderReadsARitualSession_ShouldGetTheSameNotFoundAsForAnUnknownId()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, hidden) = await ArrangeAsync(database, SeedIds.Projects.Part);

        var unknown = await CallAsync(TestUser.Joel, $$"""{"session":"{{Guid.NewGuid()}}"}""");
        var outsider = await CallAsync(TestUser.Joel, $$"""{"session":"{{hidden}}"}""");

        var unknownError = unknown.Structured().GetProperty("error");
        var outsiderError = outsider.Structured().GetProperty("error");
        unknownError.GetProperty("code").GetString().ShouldBe("not_found");
        outsiderError.GetRawText().ShouldBe(unknownError.GetRawText(), "code, message and field are the same");
        outsider.Texts().ShouldBe(unknown.Texts());
    }

    [Test]
    public async Task GetAgentSession_WhenAMemberAndAnAdminReadAnEndedRitualSession_ShouldShowTheAdminWhatOnlyAnAdminMaySee()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, session) = await ArrangeAsync(database, SeedIds.Projects.Ship, "failed", AgentEndReasons.DeliveryFailed);

        var admin = (await CallAsync(TestUser.Joel, $$"""{"session":"{{session}}"}""")).Structured();
        var member = await CallAsync(TestUser.Priya, $$"""{"session":"{{session}}"}""");

        admin.GetProperty("session").GetProperty("end_detail").GetString().ShouldBe(Detail);
        admin.GetProperty("deliveries").GetArrayLength().ShouldBe(1);
        var seen = member.Structured();
        seen.GetProperty("session").TryGetProperty("end_detail", out _).ShouldBeFalse();
        seen.GetProperty("deliveries").GetArrayLength().ShouldBe(0);
        member.Texts().ShouldAllBe(text => !text.Contains("relay-host.internal"));
    }

    [Test]
    public async Task GetAgentSession_WhenARitualSessionHasMoreActivitiesThanTheLimit_ShouldPageNewestFirst()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, session) = await ArrangeAsync(database, SeedIds.Projects.Ship, "working");
        var start = TimeProvider.System.GetUtcNow().AddMinutes(-10);
        foreach (var n in Enumerable.Range(1, 3))
        {
            var at = start.AddSeconds(n);
            var body = $"Step {n}";
            await database.ExecuteAsync(
                "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (gen_random_uuid(), @session, 'thought', @body, @at)", new { session, body, at });
        }

        var first = (await CallAsync(TestUser.Priya, $$"""{"session":"{{session}}","limit":2}""")).Structured();
        var cursor = first.GetProperty("next_before").GetString();
        var second = (await CallAsync(TestUser.Priya, $$"""{"session":"{{session}}","limit":2,"before":"{{cursor}}"}""")).Structured();

        first.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("body").GetString()).ShouldBe(["Step 3", "Step 2"]);
        second.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("body").GetString()).ShouldBe(["Step 1"]);
        second.TryGetProperty("next_before", out var next).ShouldBe(false, next.ToString());
    }
}
