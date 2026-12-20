using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// A new key is checked against Cursor (ListModelsAsync) when a connection is created or its key is replaced: a refused key is a validation error
// on apiKey and nothing is saved. An edit that sends no key makes no call. The key never comes back in an answer.
[TestFixture]
public class CursorConnectionKeyTests : CursorAdminFixture
{
    private async Task<AgentConnectionDto> CreatedAsync(string name, string key)
        => (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, key)))).Value.Connection;

    private async Task<int> CountNamedAsync(string name)
    {
        var (all, _) = await AgentConnectionsWire.ReadAsync<List<AgentConnectionDto>>(await Api.GetAsync(AgentConnectionsWire.Route));
        return all.Count(c => c.Name == name);
    }

    [Test]
    public async Task Create_WhenSaved_ShouldAskCursorWithThatKeyAndOrigin()
    {
        var key = NewKey();

        await CreatedAsync($"Key check {Guid.NewGuid():N}", key);

        var calls = CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key);
        calls.ShouldHaveSingleItem().Call.ApiOrigin.ShouldBe("https://api.cursor.com");
    }

    [TestCase(401)]
    [TestCase(403)]
    public async Task Create_WhenCursorRefusesTheKey_ShouldBlameApiKeyAndSaveNothing(int status)
    {
        var key = NewKey();
        var name = $"Refused {Guid.NewGuid():N}";
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), status, $"{{\"error\":\"bad key {key}\"}}");

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, key));
        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);

        error.Field.ShouldBe("apiKey");
        error.Error.ShouldContain("agent scope");
        error.Error.ShouldNotContain(key);
        (await CountNamedAsync(name)).ShouldBe(0);
    }

    [Test]
    public async Task Create_WhenCursorIsDown_ShouldBlameApiKeyWithoutTheBodyAndSaveNothing()
    {
        var key = NewKey();
        var name = $"Down {Guid.NewGuid():N}";
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 503, $"upstream says {key}");

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, key));
        var text = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        text.ShouldContain("apiKey");
        text.ShouldNotContain(key);
        (await CountNamedAsync(name)).ShouldBe(0);
    }

    [Test]
    public async Task Create_WhenCursorCannotBeReached_ShouldBlameTheApiOrigin()
    {
        var name = $"Unreachable {Guid.NewGuid():N}";
        FakeCursor.Script(nameof(ICursorAgentsApi.ListModelsAsync), new CursorApiException(null, "no route", CursorRefusalKind.Transient));

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, NewKey()));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("cursor.apiOrigin");
        (await CountNamedAsync(name)).ShouldBe(0);
    }

    [Test]
    public async Task Create_WhenTheNameIsTaken_ShouldNotCallCursor()
    {
        var name = $"Taken {Guid.NewGuid():N}";
        await CreatedAsync(name, NewKey());
        var key = NewKey();

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body(name, key));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("name");
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).ShouldBeEmpty();
    }

    [Test]
    public async Task Update_WhenANewKeyIsSent_ShouldCheckItAndReplaceTheSavedOne()
    {
        var created = await CreatedAsync($"Rotate {Guid.NewGuid():N}", NewKey());
        var fresh = NewKey();

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body(created.Name, fresh));
        var (updated, text) = await AgentConnectionsWire.ReadAsync<AgentConnectionDto>(response);

        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), fresh).ShouldHaveSingleItem();
        updated.ApiKeyLast4.ShouldBe(fresh[^4..]);
        text.ShouldNotContain(fresh);
        (await AgentConnectionsWire.GetAsync(Host, created.Id))!.ApiKey.ShouldBe(fresh);
    }

    [Test]
    public async Task Update_WhenCursorRefusesTheNewKey_ShouldBlameApiKeyAndKeepTheOldOne()
    {
        var old = NewKey();
        var created = await CreatedAsync($"Rotate refused {Guid.NewGuid():N}", old);
        var fresh = NewKey();
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 401, "no");

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body("Renamed " + created.Name, fresh));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("apiKey");
        var kept = await AgentConnectionsWire.GetAsync(Host, created.Id);
        kept!.ApiKey.ShouldBe(old);
        kept.Name.ShouldBe(created.Name);
    }

    [Test]
    public async Task Update_WhenNoKeyIsSent_ShouldMakeNoCall()
    {
        var key = NewKey();
        var created = await CreatedAsync($"No call {Guid.NewGuid():N}", key);
        var before = CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).Count;

        using var response = await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body(created.Name, null));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).Count.ShouldBe(before);
    }
}
