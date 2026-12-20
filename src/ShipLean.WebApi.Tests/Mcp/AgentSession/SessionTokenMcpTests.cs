using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch.Cursor;
using ShipLean.WebApi.Tests.Mcp.Payloads;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.AgentSession;

// /mcp with a session token (shl_as_...): the person who started the session, stamped with the connection's name, for the session's item and its
// children only, with the tools in AgentSessionTools.Allowed, and only while the session is live.
[TestFixture]
public class SessionTokenMcpTests : McpFixture
{
    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<IToolPayloads>();
        services.AddSingleton<FakeToolPayloads>();
        services.AddSingleton<IToolPayloads>(sp => sp.GetRequiredService<FakeToolPayloads>());
    };

    private FakeToolPayloads Payloads => Host.Services.GetRequiredService<FakeToolPayloads>();

    private async Task<Arranged> ArrangeAsync(string state = "working")
    {
        await using var database = await OpenDatabaseAsync();
        var cursor = await CursorDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), Host.Services, state: state);
        var key = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id = cursor.ItemId });
        var other = await new WorkItemBuilder(cursor.Project.Project.Id).WithType("task").WithTitle("Another task").InsertAsync(database);
        var otherKey = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @other", new { other });
        var token = await Host.Services.GetRequiredService<IAgentSessionTokens>().IssueAsync(cursor.SessionId);
        return new Arranged(cursor, key, other, otherKey, token);
    }

    private async Task<int> CommentCountAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<int>("SELECT count(*)::int FROM comment WHERE work_item_id = @itemId", new { itemId });
    }

    [Test]
    public async Task Comment_WhenOnTheSessionsItem_ShouldBeStampedWithTheConnectionNameAsTheCreator()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        var connectionName = await database.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @id", new { id = arranged.Cursor.ConnectionId });

        var reply = await CallToolAsync(arranged.Token, "comment", $$"""{"item":"{{arranged.Key}}","text":"Started."}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("agent_name").GetString().ShouldBe($"{connectionName} (cursor-cloud)");
        var author = await database.QuerySingleAsync<Guid>("SELECT author_id FROM comment WHERE work_item_id = @id", new { id = arranged.Cursor.ItemId });
        author.ShouldBe(CursorDispatchArrange.CreatorId);
    }

    [Test]
    public async Task Comment_WhenOnAChildOfTheSessionsItem_ShouldWork()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE work_item SET parent_id = @parent, parent_type = 'story' WHERE id = @child", new { parent = arranged.Cursor.ItemId, child = arranged.OtherId });

        var reply = await CallToolAsync(arranged.Token, "comment", $$"""{"item":"{{arranged.OtherKey}}","text":"On the child."}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        (await CommentCountAsync(arranged.OtherId)).ShouldBe(1);
    }

    [Test]
    public async Task Comment_WhenOnAnotherItem_ShouldBeForbiddenAndWriteNothing()
    {
        var arranged = await ArrangeAsync();

        var reply = await CallToolAsync(arranged.Token, "comment", $$"""{"item":"{{arranged.OtherKey}}","text":"Not yours."}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("forbidden");
        (await CommentCountAsync(arranged.OtherId)).ShouldBe(0);
    }

    [Test]
    public async Task UpdateProgress_WhenABatchHoldsOneForeignKey_ShouldBeForbiddenAndWriteNothing()
    {
        var arranged = await ArrangeAsync();

        var reply = await CallToolAsync(
            arranged.Token, "update_progress", $$"""{"item":"{{arranged.Key}}","note":"Progress.","batch":[{"item":"{{arranged.Key}}"},{"item":"{{arranged.OtherKey}}"}]}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("forbidden");
        (await CommentCountAsync(arranged.Cursor.ItemId)).ShouldBe(0);
    }

    [Test]
    public async Task AttachMarkdown_WhenAPayloadFillsAForeignItem_ShouldBeForbidden()
    {
        var arranged = await ArrangeAsync();
        var payload = Payloads.AddObject(
            "attach_markdown", $$"""{"feature":"{{arranged.OtherKey}}","name":"notes.md","content":"# Notes"}""", CursorDispatchArrange.CreatorId, null);

        var reply = await CallToolAsync(arranged.Token, "attach_markdown", $$"""{"name":"notes.md","payload":"{{payload}}"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("forbidden");
    }

    [Test]
    public async Task PickUp_WhenTheToolIsOutsideTheAllowlist_ShouldBeForbidden()
    {
        var arranged = await ArrangeAsync();

        var reply = await CallToolAsync(arranged.Token, "pick_up", $$"""{"item":"{{arranged.Key}}"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("forbidden");
    }

    [Test]
    public async Task ToolsList_WhenCalledWithASessionToken_ShouldStillAnswer()
    {
        var arranged = await ArrangeAsync();

        var reply = await PostAsync(arranged.Token, """{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}""");

        reply.Status.ShouldBe(HttpStatusCode.OK);
        reply.Body.ShouldContain("attach_run_log");
    }

    [TestCase("completed")]
    [TestCase("failed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    public async Task Call_WhenTheSessionIsNotLive_ShouldAnswer401(string state)
    {
        var arranged = await ArrangeAsync(state);

        var reply = await CallToolAsync(arranged.Token, "get_work_item", $$"""{"key":"{{arranged.Key}}"}""");

        reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Call_WhenTheSessionEndsAfterTheTokenWorked_ShouldAnswer401()
    {
        var arranged = await ArrangeAsync();
        (await CallToolAsync(arranged.Token, "get_work_item", $$"""{"key":"{{arranged.Key}}"}""")).IsToolError().ShouldBeFalse();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed', ended_at = now(), end_reason = 'completed' WHERE id = @id", new { id = arranged.Cursor.SessionId });

        var reply = await CallToolAsync(arranged.Token, "get_work_item", $$"""{"key":"{{arranged.Key}}"}""");

        reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Call_WhenTheTokenIsUnknown_ShouldAnswer401()
    {
        var reply = await CallToolAsync("shl_as_NotAKnownToken0000000000000000000000000000", "get_work_item", """{"key":"SHIP-1"}""");

        reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Call_WhenTheSessionHasBeenSilent_ShouldMoveItsLastActivityAndMarkItContacted()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE agent_session SET last_activity_at = now() - interval '25 minutes' WHERE id = @id", new { id = arranged.Cursor.SessionId });

        var reply = await CallToolAsync(arranged.Token, "get_work_item", $$"""{"key":"{{arranged.Key}}"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var row = await database.QuerySingleAsync<(bool Moved, bool Contacted)>(
            "SELECT last_activity_at > now() - interval '5 minutes' AS Moved, agent_contacted_at IS NOT NULL AS Contacted FROM agent_session WHERE id = @id",
            new { id = arranged.Cursor.SessionId });
        row.Moved.ShouldBeTrue();
        row.Contacted.ShouldBeTrue();
    }

    [Test]
    public async Task Call_WhenRefusedAsForeign_ShouldStillCountAsTheAgentReachingShipLean()
    {
        var arranged = await ArrangeAsync();

        await CallToolAsync(arranged.Token, "comment", $$"""{"item":"{{arranged.OtherKey}}","text":"Not yours."}""");

        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<DateTimeOffset?>("SELECT agent_contacted_at FROM agent_session WHERE id = @id", new { id = arranged.Cursor.SessionId })).ShouldNotBeNull();
    }

    // The database is shared by the tests of this fixture, so each of these restores the creator before it ends.
    [Test]
    public async Task Call_WhenTheCreatorIsDisabledMidSession_ShouldAnswer401AndNotMoveLastActivity()
    {
        var arranged = await ArrangeAsync();
        (await CallToolAsync(arranged.Token, "get_work_item", $$"""{"key":"{{arranged.Key}}"}""")).IsToolError().ShouldBeFalse();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE agent_session SET last_activity_at = now() - interval '25 minutes' WHERE id = @id", new { id = arranged.Cursor.SessionId });
        await database.ExecuteAsync("UPDATE app_user SET disabled_at = now() WHERE id = @id", new { id = CursorDispatchArrange.CreatorId });
        try
        {
            var reply = await CallToolAsync(arranged.Token, "comment", $$"""{"item":"{{arranged.Key}}","text":"Still here."}""");

            reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
            (await CommentCountAsync(arranged.Cursor.ItemId)).ShouldBe(0);
            (await database.QuerySingleAsync<bool>("SELECT last_activity_at < now() - interval '20 minutes' FROM agent_session WHERE id = @id", new { id = arranged.Cursor.SessionId })).ShouldBeTrue();
        }
        finally
        {
            await database.ExecuteAsync("UPDATE app_user SET disabled_at = NULL WHERE id = @id", new { id = CursorDispatchArrange.CreatorId });
        }
    }

    [Test]
    public async Task Call_WhenTheCreatorLeftTheProjectMidSession_ShouldAnswer401ForEveryTool()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        var member = new { user = CursorDispatchArrange.CreatorId, project = arranged.Cursor.Project.Project.Id };
        await database.ExecuteAsync("UPDATE project_member SET archived_at = now() WHERE user_id = @user AND project_id = @project", member);
        try
        {
            var reply = await CallToolAsync(arranged.Token, "attach_run_log", """{"log":"Late log."}""");

            reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
        }
        finally
        {
            await database.ExecuteAsync("UPDATE project_member SET archived_at = NULL WHERE user_id = @user AND project_id = @project", member);
        }
    }

    private sealed record Arranged(CursorDispatchArrange Cursor, string Key, Guid OtherId, string OtherKey, string Token);
}
