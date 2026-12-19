using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.DesignReview;

// ux_agent_session_live holds one implement-style session per item; a design session has its own index, one per item and design name.
[TestFixture]
public class DesignAgentSessionIndexTests : ApiFixture
{
    private AgentSessionStarter Starter => Host.Services.GetRequiredService<AgentSessionStarter>();

    private static async Task InsertDesignSessionAsync(NpgsqlConnection database, Guid item, Guid connection, string name)
        => await database.ExecuteAsync(
            """
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode, design_name)
            VALUES (@id, @item, @connection, 'working', 'https://github.com/ShipLean/ShipLean.git', 'main', now(), @by, now(), 'design', @name)
            """,
            new { id = Guid.CreateVersion7(), item, connection, by = SeedIds.Users.Joel, name });

    [Test]
    public async Task AgentSession_WhenADesignSessionIsLive_ShouldStillStartAnImplementSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arrange = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arrange.CreateItemAsync(Api);
        await InsertDesignSessionAsync(database, item.Id, arrange.ConnectionId!.Value, "review.html");

        var outcome = await Starter.StartAsync(item.Id, SeedIds.Users.Joel, null, null, null, CancellationToken.None);

        outcome.SessionId.ShouldNotBeNull();
        (await database.QuerySingleAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @id AND mode = 'design' AND state = 'working'", new { id = item.Id })).ShouldBe(1);
        (await database.QuerySingleAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @id AND mode <> 'design' AND state = 'submitted'", new { id = item.Id })).ShouldBe(1);
    }

    [Test]
    public async Task AgentSession_WhenTheSameDesignHasTwoLiveSessions_ShouldViolateTheDesignIndex()
    {
        await using var database = await OpenDatabaseAsync();
        var arrange = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arrange.CreateItemAsync(Api);
        var connection = arrange.ConnectionId!.Value;
        await InsertDesignSessionAsync(database, item.Id, connection, "review.html");

        var refused = await Should.ThrowAsync<PostgresException>(() => InsertDesignSessionAsync(database, item.Id, connection, "review.html"));
        await InsertDesignSessionAsync(database, item.Id, connection, "other.html");

        (refused.SqlState, refused.ConstraintName).ShouldBe((PostgresErrorCodes.UniqueViolation, "ux_agent_session_live_design"));
    }

    [Test]
    public async Task AgentSession_WhenModeAndDesignNameDisagree_ShouldViolateTheNameCheck()
    {
        await using var database = await OpenDatabaseAsync();
        var arrange = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arrange.CreateItemAsync(Api);

        var refused = await Should.ThrowAsync<PostgresException>(() => database.ExecuteAsync(
            """
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode, design_name)
            VALUES (@id, @item, @connection, 'working', 'https://github.com/ShipLean/ShipLean.git', 'main', now(), @by, now(), 'implement', 'review.html')
            """,
            new { id = Guid.CreateVersion7(), item = item.Id, connection = arrange.ConnectionId!.Value, by = SeedIds.Users.Joel }));

        refused.ConstraintName.ShouldBe("ck_agent_session_design_name");
    }
}
