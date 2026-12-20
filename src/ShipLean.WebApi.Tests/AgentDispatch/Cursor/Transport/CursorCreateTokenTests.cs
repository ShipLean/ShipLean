using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorCreateTokenTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenCreated_ShouldLaunchTheAgentWithALiveSessionTokenThatIsNeverStored()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        await using var database = await OpenDatabaseAsync();
        var row = CreatedRow(arranged);
        await database.ExecuteAsync(
            "INSERT INTO agent_delivery (id, session_id, seq, action, body, next_attempt_at, status, created_at) VALUES (@id, @sessionId, 1, 'created', @body::jsonb, now(), 'sent', now())",
            new { id = row.Id, sessionId = row.SessionId, body = row.Body });

        await Transport.SendAsync(row, await ConnectionAsync(arranged), CancellationToken.None);

        var create = (CursorAgentCreate)CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).ShouldHaveSingleItem().Arguments[0];
        var token = create.McpServers.Single().Headers!["Authorization"]["Bearer ".Length..];
        var identity = await Host.Services.GetRequiredService<IAgentSessionTokens>().FindLiveAsync(token);
        identity.ShouldNotBeNull().SessionId.ShouldBe(arranged.SessionId);
        identity.CreatorId.ShouldBe(CursorDispatchArrange.CreatorId);
        var stored = await database.QueryAsync<string>("SELECT body::text FROM agent_delivery WHERE session_id = @id", new { id = arranged.SessionId });
        stored.ShouldNotBeEmpty();
        stored.ShouldAllBe(body => !body.Contains(token));
    }
}
