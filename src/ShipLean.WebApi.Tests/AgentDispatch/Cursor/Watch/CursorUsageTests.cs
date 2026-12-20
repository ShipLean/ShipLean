using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorUsageTests : CursorWatchFixture
{
    [Test]
    public async Task ReadAsync_WhenTheRunEnded_ShouldStoreItsUsageOnTheSessionAndTheSessionReadShouldReturnIt()
    {
        var arranged = await ArrangeAsync(agentId: "bc-usage-1");
        Doubles.Api.ScriptStream([Status("FINISHED")]);
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetUsageAsync), new CursorUsage(1200, 340, 0.42m));

        await ReadAsync(arranged);

        var sessions = await Host.Services.GetRequiredService<AgentPanelReader>().SessionsAsync(arranged.ItemId, ProjectRole.Admin, CancellationToken.None);
        sessions.ShouldHaveSingleItem().Usage.ShouldBe(new AgentUsageDto(1200, 340, 0.42m));
    }

    [Test]
    public async Task ReadAsync_WhenCursorGivesNoUsage_ShouldStillEndTheSessionAndStoreNone()
    {
        var arranged = await ArrangeAsync(agentId: "bc-usage-2");
        Doubles.Api.ScriptStream([Status("FINISHED")]);
        Doubles.Api.Refuse(nameof(ICursorAgentsApi.GetUsageAsync), 500, "usage is down");

        await ReadAsync(arranged);

        (await SessionAsync(arranged)).State.ShouldBe("completed");
        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<string?>("SELECT usage::text FROM agent_session WHERE id = @id", new { id = arranged.SessionId })).ShouldBeNull();
    }

    [Test]
    public async Task ReadAsync_WhenTheSessionHasNoUsage_ShouldReadItAsNull()
    {
        var arranged = await ArrangeAsync(agentId: "bc-usage-3");

        var sessions = await Host.Services.GetRequiredService<AgentPanelReader>().SessionsAsync(arranged.ItemId, ProjectRole.Admin, CancellationToken.None);

        sessions.ShouldHaveSingleItem().Usage.ShouldBeNull();
    }
}
