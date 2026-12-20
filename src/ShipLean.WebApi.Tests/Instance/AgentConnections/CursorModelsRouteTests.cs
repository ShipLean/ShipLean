using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections;

// GET cursor-models: instance admins only, and only for a Cursor connection. Only the shape is asserted: the list is a stand-in.
[TestFixture]
public class CursorModelsRouteTests : ApiFixture
{
    private async Task<Guid> CreateCursorAsync(string name)
    {
        var body = new { name, receiverUrl = "ignored", type = AgentConnectionTypes.CursorCloud, cursor = new CursorConnectionSettings(), apiKey = "key_0123456789abcdef" };
        return (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, body))).Value.Connection.Id;
    }

    [Test]
    public async Task CursorModels_WhenNonAdminOrUnknownOrNotCursor_ShouldBeRefused()
    {
        var id = await CreateCursorAsync("Models guarded");
        var linear = (await AgentConnectionsWire.CreateAsync(Api, "Not cursor")).Connection.Id;

        using var nonAdmin = await Api.ActingAs(TestUser.Mei).GetAsync($"{AgentConnectionsWire.Route}/{id}/cursor-models");
        using var unknown = await Api.GetAsync($"{AgentConnectionsWire.Route}/{Guid.NewGuid()}/cursor-models");
        using var notCursor = await Api.GetAsync($"{AgentConnectionsWire.Route}/{linear}/cursor-models");

        (await ApiClient.ReadApiErrorAsync(nonAdmin, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await ApiClient.ReadApiErrorAsync(unknown, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(notCursor, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task CursorModels_WhenAdminAsks_ShouldReturnModels()
    {
        var id = await CreateCursorAsync("Models listed");

        var (models, _) = await AgentConnectionsWire.ReadAsync<List<CursorModelDto>>(await Api.GetAsync($"{AgentConnectionsWire.Route}/{id}/cursor-models"));

        models.ShouldNotBeEmpty();
        models.ShouldAllBe(m => m.Id.Length > 0 && m.Name.Length > 0);
    }
}
