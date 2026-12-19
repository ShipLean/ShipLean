using System.Net;
using System.Net.Http.Json;
using Dapper;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// The Agent section of the page (C1) and End session (C5/C6).
[TestFixture]
[NonParallelizable]
public class DesignAgentSectionTests : DesignBatchFixture
{
    private async Task SetConnectionAsync(bool connected)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE project SET agent_connection_id = (SELECT id FROM agent_connection WHERE name = 'Batch test') WHERE id = @project AND @connected",
            new { project = SeedIds.Projects.Ship, connected });
        if (!connected)
        {
            await connection.ExecuteAsync("UPDATE project SET agent_connection_id = NULL WHERE id = @project", new { project = SeedIds.Projects.Ship });
        }
    }

    private async Task<DesignAgentDto?> AgentOfAsync(string name) => (await Api.GetJsonAsync<DesignReviewDto>(ReviewUrl(name))).Agent;

    [Test]
    public async Task AgentSection_WhenNoConnection_ShouldBeNull()
    {
        var (name, _) = await ArrangeDesignAsync();
        await SetConnectionAsync(false);

        (await AgentOfAsync(name)).ShouldBeNull();
    }

    [Test]
    public async Task AgentSection_ShouldListNewItemsFromEveryoneAsNextBatch()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var answer = await AddAnswerAsync(name, attachment, "Option");
        var comment = await AddCommentAsync(name, attachment, "A comment");

        var agent = await AgentOfAsync(name);

        agent.ShouldNotBeNull();
        agent.State.ShouldBe(DesignSessionState.None);
        agent.NextBatch.ShouldBe([answer, comment], ignoreOrder: true);
        agent.OlderOpen.ShouldBeEmpty();
    }

    [Test]
    public async Task AgentSection_ShouldOfferOlderOpenCommentsUnticked()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var old = await AddCommentAsync(name, attachment, "Older");
        var first = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [old], null));
        var batch = (await first.Content.ReadFromJsonAsync<DesignBatchDto>(JsonSerializerOptions.Web))!;
        await ReturnBatchAsync(batch.Id);
        var fresh = await AddCommentAsync(name, attachment, "Newer");

        var agent = await AgentOfAsync(name);

        agent.ShouldNotBeNull();
        agent.State.ShouldBe(DesignSessionState.Waiting);
        agent.NextBatch.ShouldBe([fresh]);
        agent.OlderOpen.ShouldBe([old]);
        agent.Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Returned);
    }

    [Test]
    public async Task End_ShouldFailTheOpenBatch()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var answer = await AddAnswerAsync(name, attachment, "Settled answer");
        var comment = await AddCommentAsync(name, attachment, "Open comment");
        var first = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [answer, comment], null));
        var batch = (await first.Content.ReadFromJsonAsync<DesignBatchDto>(JsonSerializerOptions.Web))!;

        using var end = await Api.PostJsonAsync(EndUrl, new DesignSessionEndRequest(name));

        end.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Sessions.Ended.ShouldHaveSingleItem().DesignName.ShouldBe(name);
        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE id = @id", new { id = batch.Id })).ShouldBe("failed");
        var agent = await AgentOfAsync(name);
        agent.ShouldNotBeNull();
        agent.State.ShouldBe(DesignSessionState.Failed);
        // A fresh session starts with nothing in its head: the next batch offers every answer and every open comment.
        agent.NextBatch.ShouldBe([answer, comment], ignoreOrder: true);
    }
}
