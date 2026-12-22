using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// The Cursor key never reaches a log: not when a connection is created or edited, not when Cursor refuses the key or is down, and not in
// Test connection or the model list. The host's logger is RecordedLogs, which keeps each event's message, properties, scopes and exception.
[TestFixture]
public class CursorConnectionLogLeakTests : CursorAdminFixture
{
    private async Task<AgentConnectionDto> CreatedAsync(string key, string auth = CursorAuthModes.ServiceAccount)
        => (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(
            await Api.PostJsonAsync(AgentConnectionsWire.Route, Body($"Logs {Guid.NewGuid():N}", key, new CursorConnectionSettings(Auth: auth))))).Value.Connection;

    private IEnumerable<string> LoggedWith(string key) => Logs.Events.Where(e => e.Contains(key, StringComparison.Ordinal));

    [Test]
    public async Task Create_WhenSaved_ShouldNotLogTheKey()
    {
        var key = NewKey();

        await CreatedAsync(key);

        Logs.Events.ShouldNotBeEmpty("the recorder is the host's logger");
        LoggedWith(key).ShouldBeEmpty();
    }

    [Test]
    public async Task Update_WhenANewKeyIsSent_ShouldNotLogEitherKey()
    {
        var old = NewKey();
        var fresh = NewKey();
        var created = await CreatedAsync(old);

        (await Api.PutJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}", Body(created.Name, fresh))).Dispose();

        LoggedWith(old).ShouldBeEmpty();
        LoggedWith(fresh).ShouldBeEmpty();
    }

    [TestCase(401)]
    [TestCase(403)]
    [TestCase(503)]
    public async Task Create_WhenCursorRefusesOrIsDown_ShouldNotLogTheKeyOrCursorsBody(int status)
    {
        var key = NewKey();
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), status, $"refused {key}");

        (await Api.PostJsonAsync(AgentConnectionsWire.Route, Body($"Logs refused {Guid.NewGuid():N}", key))).Dispose();

        LoggedWith(key).ShouldBeEmpty();
    }

    [Test]
    public async Task Test_WhenTheSubTokenIsRefused_ShouldNotLogTheKey()
    {
        var key = NewKey();
        var created = await CreatedAsync(key);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.MintSubTokenAsync), 403, $"forbidden for {key}");

        (await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{created.Id}/test")).Dispose();

        LoggedWith(key).ShouldBeEmpty();
    }

    [Test]
    public async Task CursorModels_WhenCursorRefuses_ShouldNotLogTheKey()
    {
        var key = NewKey();
        var created = await CreatedAsync(key);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 401, $"bad {key}");

        (await Api.GetAsync($"{AgentConnectionsWire.Route}/{created.Id}/cursor-models")).Dispose();

        LoggedWith(key).ShouldBeEmpty();
    }
}
