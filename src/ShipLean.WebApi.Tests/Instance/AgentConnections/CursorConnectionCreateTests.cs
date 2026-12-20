using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections;

// Creating a cursor-cloud connection: the key goes in encrypted and never comes out of a read.
[TestFixture]
public class CursorConnectionCreateTests : ApiFixture
{
    private const string Key = "key_0123456789abcdef";

    private static readonly CursorConnectionSettings Settings = new("https://api.cursor.com", CursorAuthModes.SharedKey, "build-pool", "composer-2", null, false, true, 7);

    private static object Body(string name, string? key = Key, CursorConnectionSettings? settings = null)
        => new { name, receiverUrl = "ignored", type = AgentConnectionTypes.CursorCloud, cursor = settings ?? Settings, apiKey = key };

    [Test]
    public async Task CursorConnection_WhenCreated_ShouldReadBackWithoutTheKey()
    {
        var (issued, text) = await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, Body("Cursor pool")));

        issued.Connection.Type.ShouldBe(AgentConnectionTypes.CursorCloud);
        issued.Connection.ApiKeyLast4.ShouldBe("cdef");
        issued.Connection.Cursor.ShouldBe(Settings);
        issued.Connection.ReceiverUrl.ShouldBe("https://api.cursor.com");
        issued.SigningSecret.ShouldBeNull();
        issued.CallbackToken.ShouldBeNull();
        text.ShouldNotContain(Key);
        var (_, listText) = await AgentConnectionsWire.ReadAsync<List<AgentConnectionDto>>(await Api.GetAsync(AgentConnectionsWire.Route));
        listText.ShouldNotContain(Key);
        var read = await AgentConnectionsWire.GetAsync(Host, issued.Connection.Id);
        read!.ApiKey.ShouldBe(Key);
        read.Cursor.ShouldBe(Settings);
        await using var connection = await OpenDatabaseAsync();
        var stored = await Dapper.SqlMapper.QuerySingleAsync<string>(connection, "SELECT t::text FROM agent_connection t WHERE id = @id", new { id = issued.Connection.Id });
        stored.ShouldNotContain(Key);
    }

    [Test]
    public async Task LinearConnection_WhenRead_ShouldHaveNoCursorFields()
    {
        var issued = await AgentConnectionsWire.CreateAsync(Api, "Plain relay");

        issued.Connection.Cursor.ShouldBeNull();
        issued.Connection.ApiKeyLast4.ShouldBeNull();
        (await AgentConnectionsWire.GetAsync(Host, issued.Connection.Id))!.ApiKey.ShouldBeNull();
    }

    [Test]
    public async Task CursorConnection_WhenKeyMissing_ShouldBeValidationOnApiKey()
    {
        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body("No key", key: " "));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("apiKey");
    }

    [Test]
    public async Task CursorConnection_WhenLimitOutOfRange_ShouldBeValidationOnThatField()
    {
        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body("Too many", settings: Settings with { MaxLiveSessionsPerProject = 51 }));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("cursor.maxLiveSessionsPerProject");
    }
}
