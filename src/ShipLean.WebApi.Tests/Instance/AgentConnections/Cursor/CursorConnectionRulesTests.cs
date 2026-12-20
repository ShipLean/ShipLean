using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// What a cursor-cloud connection must satisfy to be saved: origins, pool name, the live-session cap and the shape of the key.
[TestFixture]
public class CursorConnectionRulesTests : CursorAdminFixture
{
    private async Task<string?> RefusedFieldAsync(object body)
    {
        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, body);
        return (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field;
    }

    private async Task<AgentConnectionDto> CreatedAsync(object body)
        => (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, body))).Value.Connection;

    [TestCase("http://api.example.com")]
    [TestCase("ftp://api.example.com")]
    [TestCase("https://user:pw@api.example.com")]
    [TestCase("not a url")]
    public async Task Create_WhenApiOriginIsNotHttps_ShouldBlameTheApiOriginField(string origin)
    {
        var field = await RefusedFieldAsync(Body($"Origin {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(ApiOrigin: origin)));

        field.ShouldBe("cursor.apiOrigin");
    }

    [Test]
    public async Task Create_WhenApiOriginIsHttpOnLocalhost_ShouldBeSaved()
    {
        var connection = await CreatedAsync(Body($"Local {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(ApiOrigin: "http://localhost:9444")));

        connection.ReceiverUrl.ShouldBe("http://localhost:9444");
    }

    [Test]
    public async Task Create_WhenAgentOriginIsHttp_ShouldBlameTheAgentOriginField()
    {
        var field = await RefusedFieldAsync(Body($"Agent origin {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(AgentOrigin: "http://shiplean.example.com")));

        field.ShouldBe("cursor.agentOrigin");
    }

    [TestCase("bad\u0007bell")]
    [TestCase("tab\tpool")]
    [TestCase("a very long pool name that goes on and on and on and on and on and on and on and on and on and on and on and on")]
    public async Task Create_WhenPoolNameIsTooLongOrHasControlCharacters_ShouldBlameThePoolField(string pool)
    {
        var field = await RefusedFieldAsync(Body($"Pool {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(Pool: pool)));

        field.ShouldBe("cursor.pool");
    }

    [TestCase("-leading-dash")]
    [TestCase("team/eu:pool 1")]
    public async Task Create_WhenPoolNameHasOrdinaryPunctuation_ShouldBeSaved(string pool)
    {
        var connection = await CreatedAsync(Body($"Pool ok {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(Pool: pool)));

        connection.Cursor!.Pool.ShouldBe(pool);
    }

    [TestCase("https://api.cursor.com/v1")]
    [TestCase("https://api.cursor.com/?x=1")]
    public async Task Create_WhenApiOriginHasAPathOrQuery_ShouldBlameTheApiOriginField(string origin)
    {
        var field = await RefusedFieldAsync(Body($"Origin path {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(ApiOrigin: origin)));

        field.ShouldBe("cursor.apiOrigin");
    }

    [TestCase("https://shiplean.example.com/mcp")]
    [TestCase("https://shiplean.example.com/?x=1")]
    public async Task Create_WhenAgentOriginHasAPathOrQuery_ShouldBlameTheAgentOriginField(string origin)
    {
        var field = await RefusedFieldAsync(Body($"Agent path {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(AgentOrigin: origin)));

        field.ShouldBe("cursor.agentOrigin");
    }

    [Test]
    public async Task Create_WhenOriginsEndInASlash_ShouldBeSaved()
    {
        var connection = await CreatedAsync(Body($"Slash {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(ApiOrigin: "https://api.cursor.com/", AgentOrigin: "https://shiplean.example.com/")));

        connection.ReceiverUrl.ShouldBe("https://api.cursor.com/");
    }

    [Test]
    public async Task Update_WhenTheApiOriginChangesAndKeyIsNull_ShouldBlameApiKeyAndKeepTheRow()
    {
        var key = NewKey();
        var created = await CreatedAsync(Body($"Origin move {Guid.NewGuid():N}", key));

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}",
            Body(created.Name, null, new CursorConnectionSettings(ApiOrigin: "https://elsewhere.example.com")));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("apiKey");
        (await AgentConnectionsWire.GetAsync(Host, created.Id))!.ReceiverUrl.ShouldBe(created.ReceiverUrl);
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Update_WhenTheApiOriginChangesWithANewKey_ShouldCheckTheKeyAtTheNewOrigin()
    {
        var created = await CreatedAsync(Body($"Origin move key {Guid.NewGuid():N}", NewKey()));
        var fresh = NewKey();

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}",
            Body(created.Name, fresh, new CursorConnectionSettings(ApiOrigin: "https://elsewhere.example.com")));
        var (updated, _) = await AgentConnectionsWire.ReadAsync<AgentConnectionDto>(response);

        updated.ReceiverUrl.ShouldBe("https://elsewhere.example.com");
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), fresh).ShouldHaveSingleItem().Call.ApiOrigin.ShouldBe("https://elsewhere.example.com");
    }

    [Test]
    public async Task Update_WhenACursorTypeIsSentToARelayRow_ShouldBlameTheTypeField()
    {
        var relay = await AgentConnectionsWire.CreateAsync(Api, $"Relay retype {Guid.NewGuid():N}");

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{relay.Connection.Id}", Body(relay.Connection.Name, NewKey()));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("type");
    }

    [Test]
    public async Task Create_WhenPoolIsBlank_ShouldRunOnCursorsCloud()
    {
        var connection = await CreatedAsync(Body($"Cloud {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(Pool: "   ")));

        connection.Cursor!.Pool.ShouldBeNull();
    }

    [TestCase(0)]
    [TestCase(51)]
    public async Task Create_WhenCapIsOutsideOneToFifty_ShouldBlameTheCapField(int cap)
    {
        var field = await RefusedFieldAsync(Body($"Cap {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(MaxLiveSessionsPerProject: cap)));

        field.ShouldBe("cursor.maxLiveSessionsPerProject");
    }

    [TestCase(1)]
    [TestCase(50)]
    public async Task Create_WhenCapIsAtAnEdge_ShouldBeSaved(int cap)
    {
        var connection = await CreatedAsync(Body($"Edge {cap} {Guid.NewGuid():N}", NewKey(), new CursorConnectionSettings(MaxLiveSessionsPerProject: cap)));

        connection.Cursor!.MaxLiveSessionsPerProject.ShouldBe(cap);
    }

    [TestCase(null)]
    [TestCase("   ")]
    [TestCase("abc")]
    [TestCase("1234567")]
    [TestCase("has a space in it")]
    public async Task Create_WhenKeyIsMissingOrTooShort_ShouldBlameTheKeyField(string? key)
    {
        var field = await RefusedFieldAsync(Body($"Key {Guid.NewGuid():N}", key));

        field.ShouldBe("apiKey");
        FakeCursor.CallsTo(nameof(ICursorAgentsApi.ListModelsAsync)).Where(c => c.Call.BearerToken == key).ShouldBeEmpty();
    }

    [Test]
    public async Task Create_WhenKeyIsEightCharacters_ShouldShowOnlyTheLastFour()
    {
        var (issued, text) = await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(
            await Api.PostJsonAsync(AgentConnectionsWire.Route, Body($"Short {Guid.NewGuid():N}", "ab12cd34")));

        issued.Connection.ApiKeyLast4.ShouldBe("cd34");
        text.ShouldNotContain("ab12cd34");
    }

    [Test]
    public async Task Update_WhenSettingsChangeAndKeyIsNull_ShouldKeepTheKeyAndWriteTheSettings()
    {
        var key = NewKey();
        var created = await CreatedAsync(Body($"Edit {Guid.NewGuid():N}", key));

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}",
            Body(created.Name, null, new CursorConnectionSettings(Pool: "night-pool", MaxLiveSessionsPerProject: 9)));
        var (updated, _) = await AgentConnectionsWire.ReadAsync<AgentConnectionDto>(response);

        updated.ReceiverUrl.ShouldBe(created.ReceiverUrl);
        updated.Cursor!.Pool.ShouldBe("night-pool");
        updated.ApiKeyLast4.ShouldBe(key[^4..]);
        (await AgentConnectionsWire.GetAsync(Host, created.Id))!.ApiKey.ShouldBe(key);
    }

    [Test]
    public async Task Update_WhenCapIsOutOfRange_ShouldBlameTheCapField()
    {
        var created = await CreatedAsync(Body($"Edit cap {Guid.NewGuid():N}", NewKey()));

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body(created.Name, null, new CursorConnectionSettings(MaxLiveSessionsPerProject: 0)));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("cursor.maxLiveSessionsPerProject");
    }

    [Test]
    public async Task Update_WhenAnArchivedConnection_ShouldBeRefused()
    {
        var created = await CreatedAsync(Body($"Edit archived {Guid.NewGuid():N}", NewKey()));
        (await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}/archive")).Dispose();

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body(created.Name, null));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Create_WhenTypeIsLinearCompatible_ShouldIgnoreCursorAndKey()
    {
        var name = $"Relay {Guid.NewGuid():N}";
        var key = NewKey();

        var (issued, _) = await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(
            await Api.PostJsonAsync(AgentConnectionsWire.Route, new { name, receiverUrl = "https://relay.example.com/hook", cursor = new CursorConnectionSettings(MaxLiveSessionsPerProject: 99), apiKey = key }));

        issued.Connection.Type.ShouldBe(AgentConnectionTypes.LinearCompatible);
        issued.Connection.Cursor.ShouldBeNull();
        issued.Connection.ApiKeyLast4.ShouldBeNull();
        FakeCursor.Calls.Where(c => c.Call.BearerToken == key).ShouldBeEmpty();
    }

    [Test]
    public async Task Update_WhenAnExistingRelayGetsCursorFields_ShouldIgnoreThem()
    {
        var relay = await AgentConnectionsWire.CreateAsync(Api, $"Relay edit {Guid.NewGuid():N}");

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{relay.Connection.Id}",
            new { name = relay.Connection.Name, receiverUrl = "https://relay2.example.com/hook", cursor = new CursorConnectionSettings(Pool: "x"), apiKey = NewKey() });
        var (updated, _) = await AgentConnectionsWire.ReadAsync<AgentConnectionDto>(response);

        updated.Cursor.ShouldBeNull();
        updated.ApiKeyLast4.ShouldBeNull();
    }
}
