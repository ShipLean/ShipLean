using System.Net;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// A project with a connection and one session opened through Start agent, its `created` delivery due now.
internal static class SeamArrange
{
    public static async Task<(AgentDispatchArrange Arranged, Guid ItemId, Guid SessionId)> OpenSessionAsync(NpgsqlConnection database, ApiClient api, string? connectionType = null)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, api);
        if (connectionType is not null)
        {
            await database.ExecuteAsync("UPDATE agent_connection SET type = @connectionType WHERE id = @id", new { id = arranged.ConnectionId, connectionType });
        }

        var item = await arranged.CreateItemAsync(api);
        using var started = await api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        var session = (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
        await database.ExecuteAsync("UPDATE agent_delivery SET next_attempt_at = now() - interval '1 minute' WHERE session_id = @id", new { id = session.Id });
        return (arranged, item.Id, session.Id);
    }

    // The database is shared by the class, so rows left pending by an earlier test are set aside: a pass sends everything due.
    public static Task SetPendingAsideAsync(NpgsqlConnection database)
        => database.ExecuteAsync("UPDATE agent_delivery SET status = 'failed', last_error = 'Set aside by a test.' WHERE status = 'pending' AND created_at < now() - interval '1 second'");
}
