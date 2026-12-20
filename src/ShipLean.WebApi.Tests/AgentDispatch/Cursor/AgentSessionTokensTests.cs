using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

[TestFixture]
public class AgentSessionTokensTests : ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly CursorDispatchArrange.Doubles _doubles = new(Start);

    protected override Action<IServiceCollection>? ConfigureTestServices => _doubles.Services;

    private IAgentSessionTokens Tokens => Host.Services.GetRequiredService<IAgentSessionTokens>();

    private async Task<CursorDispatchArrange> ArrangeAsync(string state = "working")
    {
        await using var database = await OpenDatabaseAsync();
        return await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, state: state);
    }

    [Test]
    public async Task IssueAsync_WhenIssuedTwice_ShouldFindBothTokensWhileTheSessionIsLive()
    {
        var arranged = await ArrangeAsync();

        var first = await Tokens.IssueAsync(arranged.SessionId);
        var second = await Tokens.IssueAsync(arranged.SessionId);

        first.ShouldNotBe(second);
        first.ShouldMatch("^shl_as_[A-Za-z0-9_-]{43}$");
        var found = await Tokens.FindLiveAsync(first);
        found.ShouldNotBeNull();
        found.SessionId.ShouldBe(arranged.SessionId);
        found.WorkItemId.ShouldBe(arranged.ItemId);
        found.ProjectId.ShouldBe(arranged.Project.Project.Id);
        found.CreatorId.ShouldBe(CursorDispatchArrange.CreatorId);
        (await Tokens.FindLiveAsync(second))!.SessionId.ShouldBe(arranged.SessionId);
    }

    [Test]
    public async Task FindLiveAsync_WhenTheSessionEnded_ShouldFindNothing()
    {
        var arranged = await ArrangeAsync();
        var token = await Tokens.IssueAsync(arranged.SessionId);
        await using var database = await OpenDatabaseAsync();

        await database.ExecuteAsync("UPDATE agent_session SET state = 'completed', ended_at = now() WHERE id = @id", new { id = arranged.SessionId });

        (await Tokens.FindLiveAsync(token)).ShouldBeNull();
    }

    [Test]
    public async Task FindLiveAsync_WhenTheTokenIsUnknown_ShouldFindNothing()
    {
        await ArrangeAsync();

        (await Tokens.FindLiveAsync("shl_as_not-issued")).ShouldBeNull();
        (await Tokens.FindLiveAsync("some-other-bearer")).ShouldBeNull();
    }

    [Test]
    public async Task IssueAsync_WhenStored_ShouldKeepOnlyTheHash()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();

        var token = await Tokens.IssueAsync(arranged.SessionId);

        var rows = (await database.QueryAsync<byte[]>("SELECT hash FROM agent_session_token WHERE session_id = @id", new { id = arranged.SessionId })).ToList();
        rows.ShouldHaveSingleItem().ShouldBe(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
        var anywhere = await database.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM agent_session s WHERE s::text LIKE '%' || @token || '%')", new { token });
        anywhere.ShouldBeFalse();
    }

    [Test]
    public async Task MarkContactedAsync_WhenCalledTwice_ShouldSetTheTimeOnce()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        var first = _doubles.Clock.GetUtcNow();

        await Tokens.MarkContactedAsync(arranged.SessionId);
        _doubles.Clock.Advance(TimeSpan.FromMinutes(10));
        await Tokens.MarkContactedAsync(arranged.SessionId);

        var contacted = await database.ExecuteScalarAsync<DateTimeOffset>("SELECT agent_contacted_at FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
        contacted.ShouldBe(first);
    }
}
