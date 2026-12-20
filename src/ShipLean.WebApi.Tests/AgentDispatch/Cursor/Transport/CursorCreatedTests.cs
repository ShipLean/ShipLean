using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Events;
using ShipLean.WebApi.Tests.Sprints.Api;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorCreatedTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenCreated_ShouldCreateTheAgentAsTheCreatorOnTheSessionsRepoAndBranch()
    {
        var arranged = await ArrangeAsync(state: "submitted");

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        var call = CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).ShouldHaveSingleItem();
        call.Call.BearerToken.ShouldBe(CursorWire.SubToken);
        call.Call.ApiOrigin.ShouldBe("https://api.cursor.com");
        var create = (CursorAgentCreate)call.Arguments[0];
        create.PromptText.ShouldBe(Prompt);
        create.Repos.ShouldBe([new CursorRepo("https://github.com/ShipLean/ShipLean.git", "develop")]);
        create.Env.ShouldBeNull();
        create.Model.ShouldBeNull();
        create.AutoCreatePr.ShouldBeTrue();
        create.McpServers.ShouldHaveSingleItem().Url.ShouldBe($"{AgentOrigin}/mcp");
    }

    [Test]
    public async Task SendAsync_WhenCreated_ShouldStoreTheIdsStartTimeAndCursorUrlOnTheSession()
    {
        var arranged = await ArrangeAsync(state: "submitted");

        await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        var links = await SessionLinksAsync(arranged);
        links.AgentId.ShouldBe(AgentIdOf(arranged));
        links.RunId.ShouldBe(CursorWire.RunId);
        links.Urls.ShouldContain(CursorWire.AgentUrl);
        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<DateTimeOffset>("SELECT run_started_at FROM agent_session WHERE id = @id", new { id = arranged.SessionId }))
            .ShouldBe(Doubles.Clock.GetUtcNow());
    }

    [Test]
    public async Task SendAsync_WhenCreated_ShouldPublishAgentSessionChangedSoTheOpenPanelShowsTheCursorLink()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        using var watch = new ProjectEventWatch(Host.Services.GetRequiredService<IProjectEvents>(), arranged.Project.Project.Id);

        await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        (await watch.NextAsync<AgentSessionChanged>(e => e.SessionId == arranged.SessionId)).WorkItemId.ShouldBe(arranged.ItemId);
    }

    [Test]
    public async Task SendAsync_WhenAPoolModelAndNoAutoPrAreSet_ShouldPutThemInTheCreate()
    {
        var arranged = await ArrangeAsync(Settings(pool: "build-farm", model: "composer-2", autoCreatePr: false), state: "submitted");

        await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        var create = (CursorAgentCreate)CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).ShouldHaveSingleItem().Arguments[0];
        create.Env.ShouldBe(new CursorEnv("pool", "build-farm"));
        create.Model.ShouldBe("composer-2");
        create.AutoCreatePr.ShouldBeFalse();
    }
}
