using Microsoft.Extensions.Time.Testing;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.TestSupport.Cursor;
using Npgsql;
using Microsoft.Extensions.DependencyInjection;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

// CursorIdentity on a fake API and a clock the test advances; the people are the seeded ones.
[TestFixture]
public class CursorIdentityTests : ShipLean.TestSupport.Fixtures.ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Joel = ShipLean.TestSupport.SeedIds.Users.Joel;

    private FakeCursorApi _api = null!;
    private FakeTimeProvider _clock = null!;

    [SetUp]
    public void Arrange()
    {
        _clock = new FakeTimeProvider(Start);
        _api = new FakeCursorApi(clock: _clock);
    }

    private CursorIdentity Identity() => new(_api, Host.Services.GetRequiredService<NpgsqlDataSource>(), _clock);

    private static AgentConnection Connection(string auth = CursorAuthModes.ServiceAccount)
        => new(Guid.NewGuid(), "cursor-cloud", "Cursor", "https://api.cursor.com", "unused", null, new CursorConnectionSettings(Auth: auth), "crsr_key");

    [Test]
    public async Task BearerForAsync_WhenAskedTwice_ShouldMintOnceAndCachePerPerson()
    {
        var identity = Identity();
        var connection = Connection();

        var first = await identity.BearerForAsync(connection, Joel);
        var second = await identity.BearerForAsync(connection, Joel);

        second.ShouldBe(first);
        first.ShouldNotBe("crsr_key");
        var mints = _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync));
        mints.Count.ShouldBe(1);
        mints[0].Call.BearerToken.ShouldBe("crsr_key");
        mints[0].Arguments.Single().ShouldBe("joel@shiplean.local");
    }

    [Test]
    public async Task BearerForAsync_WhenAnotherPerson_ShouldMintAgain()
    {
        var identity = Identity();
        var connection = Connection();

        await identity.BearerForAsync(connection, Joel);
        await identity.BearerForAsync(connection, ShipLean.TestSupport.SeedIds.Users.Ana);

        _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count.ShouldBe(2);
    }

    [Test]
    public async Task BearerForAsync_WhenFiveMinutesBeforeExpiry_ShouldMintAgain()
    {
        var identity = Identity();
        var connection = Connection();
        await identity.BearerForAsync(connection, Joel);

        _clock.Advance(TimeSpan.FromMinutes(54));
        await identity.BearerForAsync(connection, Joel);
        _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count.ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(1));
        await identity.BearerForAsync(connection, Joel);
        _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count.ShouldBe(2);
    }

    [Test]
    public async Task BearerForAsync_WhenTheConnectionsKeyWasRotated_ShouldMintWithTheNewKey()
    {
        var identity = Identity();
        var connection = Connection();
        await identity.BearerForAsync(connection, Joel);

        await identity.BearerForAsync(connection with { ApiKey = "crsr_ney" }, Joel);

        var mints = _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync));
        mints.Count.ShouldBe(2);
        mints[1].Call.BearerToken.ShouldBe("crsr_ney");
    }

    [Test]
    public async Task BearerForAsync_WhenInvalidated_ShouldMintAgain()
    {
        var identity = Identity();
        var connection = Connection();
        await identity.BearerForAsync(connection, Joel);

        await identity.InvalidateAsync(connection.Id, Joel);
        await identity.BearerForAsync(connection, Joel);

        _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count.ShouldBe(2);
    }

    [Test]
    public async Task BearerForAsync_WhenSharedKey_ShouldAnswerTheKeyAndNeverMint()
    {
        var bearer = await Identity().BearerForAsync(Connection(CursorAuthModes.SharedKey), Joel);

        bearer.ShouldBe("crsr_key");
        _api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).ShouldBeEmpty();
    }

    [Test]
    public async Task BearerForAsync_WhenCursorRefusesTheMint_ShouldThrowThePlainReason()
    {
        _api.Refuse(nameof(ICursorAgentsApi.MintSubTokenAsync), 403, "forbidden");

        var thrown = await Should.ThrowAsync<CursorIdentityException>(() => Identity().BearerForAsync(Connection(), Joel));

        thrown.Message.ShouldBe("joel@shiplean.local must be an active member of the Cursor team, and the connection's key must have the agent scope.");
        thrown.InnerException.ShouldBeOfType<CursorApiException>().Status.ShouldBe(403);
    }

    [Test]
    public async Task BearerForAsync_WhenCursorIsBusy_ShouldPassTheCursorErrorThrough()
    {
        _api.Script(nameof(ICursorAgentsApi.MintSubTokenAsync), new CursorApiException(503, "busy", CursorRefusalKind.Transient));

        var thrown = await Should.ThrowAsync<CursorApiException>(() => Identity().BearerForAsync(Connection(), Joel));

        thrown.Kind.ShouldBe(CursorRefusalKind.Transient);
    }

    [TestCase(CursorRefusalKind.Other)]
    [TestCase(CursorRefusalKind.Capacity)]
    [TestCase(CursorRefusalKind.Duplicate)]
    public async Task BearerForAsync_WhenTheMintIsRefusedForAnyReasonButAuth_ShouldPassTheCursorErrorThrough(CursorRefusalKind kind)
    {
        _api.Script(nameof(ICursorAgentsApi.MintSubTokenAsync), new CursorApiException(429, "slow down", kind));

        var thrown = await Should.ThrowAsync<CursorApiException>(() => Identity().BearerForAsync(Connection(), Joel));

        thrown.Kind.ShouldBe(kind);
    }
}
