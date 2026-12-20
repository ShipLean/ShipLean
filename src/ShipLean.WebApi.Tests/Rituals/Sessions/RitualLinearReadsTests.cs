using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.LinearApi;

namespace ShipLean.WebApi.Tests.Rituals.Sessions;

// An agent reads and updates a ritual's session through /linear/graphql: the session has no issue, its url is the run's address, and another
// connection can't reach it.
[TestFixture]
public class RitualLinearReadsTests : ApiFixture
{
    private LinearApiWorld _world = null!;
    private Guid _ritual;
    private Guid _run;
    private Guid _session;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        await using var database = await OpenDatabaseAsync();
        _world = await LinearApiWorld.CreateAsync(Api, database);
        _ritual = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(database);
        (_run, _session) = await RitualSeeds.InsertStartedRunAsync(database, _ritual, _world.ConnectionA, "working");
    }

    private async Task<JsonNode> PostAsync(string document, object variables, string token)
    {
        var (status, body) = await LinearGraphQl.PostAsync(Client, token, document, variables);
        status.ShouldBe(HttpStatusCode.OK, body.ToJsonString());
        return body;
    }

    [Test]
    public async Task AgentSessionUpdate_WhenTheSessionIsARitualsOwnConnection_ShouldAnswerWithANullIssueAndTheRunsAddress()
    {
        var plan = new[] { new { content = "Check the packages", status = "inProgress" } };

        var body = await PostAsync(LinearGraphQl.Document("updateAgentSession"), new { id = _session, input = new { plan } }, _world.TokenA);

        body["errors"].ShouldBeNull(body.ToJsonString());
        body["data"]!["agentSessionUpdate"]!["agentSession"]!["id"]!.GetValue<string>().ShouldBe(_session.ToString());
        var read = await PostAsync(LinearGraphQl.Document("agentSession"), new { id = _session }, _world.TokenA);
        read["errors"].ShouldBeNull(read.ToJsonString());
        var session = read["data"]!["agentSession"]!;
        session["issue"].ShouldBeNull();
        session["url"]!.GetValue<string>().ShouldEndWith($"/p/SHIP/rituals/{_ritual}?run={_run}");
        await using var database = await OpenDatabaseAsync();
        var planSession = _session;
        (await database.ExecuteScalarAsync<string>("SELECT plan->0->>'content' FROM agent_session WHERE id = @planSession", new { planSession })).ShouldBe("Check the packages");
    }

    [Test]
    public async Task AgentSessionUpdate_WhenAnotherConnectionAsks_ShouldBeNotFound()
    {
        var update = await PostAsync(LinearGraphQl.Document("updateAgentSession"), new { id = _session, input = new { plan = Array.Empty<object>() } }, _world.TokenB);
        var read = await PostAsync(LinearGraphQl.Document("agentSession"), new { id = _session }, _world.TokenB);

        LinearGraphQl.ErrorCode(update).ShouldBe("NOT_FOUND");
        LinearGraphQl.ErrorCode(read).ShouldBe("NOT_FOUND");
    }
}
