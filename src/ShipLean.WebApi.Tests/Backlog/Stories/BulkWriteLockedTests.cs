using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch;
using static ShipLean.WebApi.Tests.Backlog.Stories.BulkWriteWire;

namespace ShipLean.WebApi.Tests.Backlog.Stories;

// The bulk endpoint over the real app when an automation holds rows. The host's subscriber is removed, so a claimed run stays claimed.
[TestFixture]
public class BulkWriteLockedTests : ApiFixture
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));

    [Test]
    public async Task Bulk_WhenRowsAreLocked_ShouldAnswer200WithTheMessages()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var held = await arranged.CreateItemAsync(Api);
        var free = await arranged.CreateItemAsync(Api);
        var moved = await AgentDispatchArrange.MoveAsync(Api, held.Id, held.Revision, arranged.Active);
        JsonObject Resolve() => new() { ["state"] = new JsonObject { ["value"] = arranged.Resolved } };

        var body = await BulkAsync(Api, arranged.Project.Id, [Item(held.Id, moved.Revision, Resolve(), null), Item(free.Id, free.Revision, Resolve(), null)]);

        Ids(body.GetProperty("written")).ShouldBe([free.Id]);
        body.GetProperty("stale").GetArrayLength().ShouldBe(0);
        var locked = body.GetProperty("locked").EnumerateArray().ShouldHaveSingleItem();
        var agent = await database.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @ConnectionId", new { arranged.ConnectionId });
        (locked.GetProperty("id").GetGuid(), locked.GetProperty("key").GetString(), locked.GetProperty("agentName").GetString()).ShouldBe((held.Id, held.Key, agent));
        locked.GetProperty("message").GetString().ShouldNotBeNull().ShouldStartWith($"{held.Key} stays in Active: {agent} ");
        (await database.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @Id", new { held.Id })).ShouldBe(arranged.Active);
    }
}
