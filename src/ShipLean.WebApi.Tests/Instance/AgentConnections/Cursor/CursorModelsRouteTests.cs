using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// GET cursor-models: instance admins only, for a live cursor-cloud connection (a relay, an archived connection or an unknown id is a 404).
// The list is Cursor's, asked with the connection's saved key.
[TestFixture]
public class CursorModelsRouteTests : CursorAdminFixture
{
    private async Task<(Guid Id, string Key)> CreateCursorAsync(string name)
    {
        var key = NewKey();
        var id = (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, key)))).Value.Connection.Id;
        return (id, key);
    }

    private static string ModelsRoute(Guid id) => $"{AgentConnectionsWire.Route}/{id}/cursor-models";

    [Test]
    public async Task CursorModels_WhenNonAdminOrUnknown_ShouldBeRefused()
    {
        var (id, _) = await CreateCursorAsync("Models guarded");

        using var nonAdmin = await Api.ActingAs(TestUser.Mei).GetAsync(ModelsRoute(id));
        using var unknown = await Api.GetAsync(ModelsRoute(Guid.NewGuid()));

        (await ApiClient.ReadApiErrorAsync(nonAdmin, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await ApiClient.ReadApiErrorAsync(unknown, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task CursorModels_WhenAdminAsks_ShouldReturnCursorsModelsFromTheSavedKey()
    {
        var (id, key) = await CreateCursorAsync($"Models listed {Guid.NewGuid():N}");
        FakeCursor.Script(nameof(ICursorAgentsApi.ListModelsAsync), new List<CursorModel> { new("m-one", "Model One"), new("m-two", "Model Two") });

        var (models, text) = await AgentConnectionsWire.ReadAsync<List<CursorModelDto>>(await Api.GetAsync(ModelsRoute(id)));

        models.ShouldBe([new CursorModelDto("m-one", "Model One"), new CursorModelDto("m-two", "Model Two")]);
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).Count.ShouldBe(2, "once on create, once for the picker");
        text.ShouldNotContain(key);
    }

    [Test]
    public async Task CursorModels_WhenCursorRefusesTheSavedKey_ShouldBeValidationWithoutTheKey()
    {
        var (id, key) = await CreateCursorAsync($"Models refused {Guid.NewGuid():N}");
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 401, $"bad {key}");

        using var response = await Api.GetAsync(ModelsRoute(id));
        var text = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        text.ShouldNotContain(key);
    }

    [Test]
    public async Task CursorModels_WhenTheConnectionIsArchived_ShouldBeNotFound()
    {
        var (id, key) = await CreateCursorAsync($"Models archived {Guid.NewGuid():N}");
        (await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{id}/archive")).Dispose();

        using var response = await Api.GetAsync(ModelsRoute(id));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).Count.ShouldBe(1, "only the create check");
    }

    [Test]
    public async Task CursorModels_WhenTheConnectionIsARelay_ShouldBeNotFound()
    {
        var relay = await AgentConnectionsWire.CreateAsync(Api, $"Relay models {Guid.NewGuid():N}");

        using var response = await Api.GetAsync(ModelsRoute(relay.Connection.Id));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
