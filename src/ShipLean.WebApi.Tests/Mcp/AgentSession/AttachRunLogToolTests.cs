using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch.Cursor;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.AgentSession;

[TestFixture]
public class AttachRunLogToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private async Task<(CursorDispatchArrange Cursor, string Token)> ArrangeAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var cursor = await CursorDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), Host.Services);
        return (cursor, await Host.Services.GetRequiredService<IAgentSessionTokens>().IssueAsync(cursor.SessionId));
    }

    [Test]
    public async Task AttachRunLog_WhenCalledWithASessionToken_ShouldStoreTheLogAsTheSessionsRunLog()
    {
        var (cursor, token) = await ArrangeAsync();

        var reply = await CallToolAsync(token, "attach_run_log", """{"log":"npm ERR! boom\nexit 1"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        await using var database = await OpenDatabaseAsync();
        var attachment = await database.QuerySingleAsync<(Guid Id, Guid WorkItemId, string Name)>(
            "SELECT a.id AS Id, a.work_item_id AS WorkItemId, a.name AS Name FROM agent_session s JOIN attachment a ON a.id = s.run_log_attachment_id WHERE s.id = @id",
            new { id = cursor.SessionId });
        attachment.WorkItemId.ShouldBe(cursor.ItemId);
        attachment.Name.ShouldBe($"agent-run-{cursor.SessionId}.log");
    }

    [Test]
    public async Task AttachRunLog_WhenTheLogIsOverOneMegabyte_ShouldBeRefusedAndStoreNothing()
    {
        var (cursor, token) = await ArrangeAsync();
        var log = new string('x', (1024 * 1024) + 1);

        var reply = await CallToolAsync(token, "attach_run_log", $$"""{"log":"{{log}}"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("validation");
        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<Guid?>("SELECT run_log_attachment_id FROM agent_session WHERE id = @id", new { id = cursor.SessionId })).ShouldBeNull();
    }

    [Test]
    public async Task AttachRunLog_WhenCalledWithAnOrdinaryAgentToken_ShouldBeForbidden()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "attach_run_log", """{"log":"text"}""");

        reply.Status.ShouldBe(HttpStatusCode.OK);
        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("forbidden");
    }
}
