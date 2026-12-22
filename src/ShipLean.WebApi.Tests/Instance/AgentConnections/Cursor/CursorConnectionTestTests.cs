using System.Net;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// Test connection on a cursor-cloud connection: the models call with the saved key, then (service-account) a sub-token for the admin's own email.
[TestFixture]
public class CursorConnectionTestTests : CursorAdminFixture
{
    private async Task<(Guid Id, string Key)> CreatedAsync(string auth)
    {
        var key = NewKey();
        var body = Body($"Tested {Guid.NewGuid():N}", key, new CursorConnectionSettings(Auth: auth));
        var id = (await AgentConnectionsWire.ReadAsync<AgentConnectionIssuedDto>(await Api.PostJsonAsync(AgentConnectionsWire.Route, body))).Value.Connection.Id;
        return (id, key);
    }

    private async Task<(AgentConnectionTestDto Result, string Text)> TestAsync(Guid id)
        => await AgentConnectionsWire.ReadAsync<AgentConnectionTestDto>(await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{id}/test"));

    [Test]
    public async Task Test_WhenModelsAndSubTokenWork_ShouldBeHealthyAndMintForTheAdmin()
    {
        var (id, key) = await CreatedAsync(CursorAuthModes.ServiceAccount);

        var (result, _) = await TestAsync(id);

        result.Reached.ShouldBeTrue();
        result.Error.ShouldBeNull();
        CallsWith(nameof(ICursorAgentsApi.ListModelsAsync), key).Count.ShouldBe(2, "once on create, once on test");
        CallsWith(nameof(ICursorAgentsApi.MintSubTokenAsync), key).ShouldHaveSingleItem().Arguments.Single().ShouldBe("joel@shiplean.local");
    }

    [Test]
    public async Task Test_WhenTheSubTokenIsRefused_ShouldNameTheAgentScopeAndTeamMembership()
    {
        var (id, key) = await CreatedAsync(CursorAuthModes.ServiceAccount);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.MintSubTokenAsync), 403, $"forbidden for {key}");

        var (result, text) = await TestAsync(id);

        result.Reached.ShouldBeFalse();
        result.HttpStatus.ShouldBe(403);
        result.Error!.ShouldContain("agent scope");
        result.Error!.ShouldContain("member of the Cursor team");
        result.Error!.ShouldContain("joel@shiplean.local");
        text.ShouldNotContain(key);
    }

    [TestCase(400)]
    [TestCase(429)]
    [TestCase(500)]
    [TestCase(503)]
    public async Task Test_WhenTheSubTokenRefusalIsNotAuth_ShouldNameCursorsStatusNotTeamMembership(int status)
    {
        var (id, key) = await CreatedAsync(CursorAuthModes.ServiceAccount);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.MintSubTokenAsync), status, $"refused for {key}");

        var (result, text) = await TestAsync(id);

        result.Reached.ShouldBeFalse();
        result.HttpStatus.ShouldBe(status);
        result.Error!.ShouldContain($"Cursor answered {status}");
        result.Error!.ShouldNotContain("member of the Cursor team");
        text.ShouldNotContain(key);
    }

    [Test]
    public async Task Test_WhenSharedKey_ShouldSkipTheSubToken()
    {
        var (id, key) = await CreatedAsync(CursorAuthModes.SharedKey);

        var (result, _) = await TestAsync(id);

        result.Reached.ShouldBeTrue();
        CallsWith(nameof(ICursorAgentsApi.MintSubTokenAsync), key).ShouldBeEmpty();
    }

    [Test]
    public async Task Test_WhenTheKeyIsRefused_ShouldSayWhyWithoutTheKey()
    {
        var (id, key) = await CreatedAsync(CursorAuthModes.ServiceAccount);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 401, $"bad key {key}");

        var (result, text) = await TestAsync(id);

        result.Reached.ShouldBeFalse();
        result.HttpStatus.ShouldBe(401);
        result.Error!.ShouldContain("agent scope");
        text.ShouldNotContain(key);
        CallsWith(nameof(ICursorAgentsApi.MintSubTokenAsync), key).ShouldBeEmpty();
    }

    [Test]
    public async Task Test_WhenCursorIsDown_ShouldSayItAnsweredAndNotBlameTheKey()
    {
        var (id, _) = await CreatedAsync(CursorAuthModes.ServiceAccount);
        FakeCursor.Refuse(nameof(ICursorAgentsApi.ListModelsAsync), 503, "overloaded");

        var (result, _) = await TestAsync(id);

        result.Reached.ShouldBeFalse();
        result.Error!.ShouldContain("503");
    }

    [Test]
    public async Task Test_WhenTheConnectionIsArchived_ShouldBeRefused()
    {
        var (id, _) = await CreatedAsync(CursorAuthModes.SharedKey);
        (await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{id}/archive")).Dispose();

        using var response = await Api.PostJsonAsync($"{AgentConnectionsWire.Route}/{id}/test");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
