using System.Net;
using Dapper;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// The Agent section of the page (C1) and End session (C5/C6).
[TestFixture]
[NonParallelizable]
public class DesignAgentSectionTests : DesignBatchFixture
{
    private async Task<DesignAgentDto?> AgentOfAsync(string name) => (await Api.GetAsync<DesignReviewDto>(ReviewUrl(name))).Agent;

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
        var batch = await first.ReadAsync<DesignBatchDto>();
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
    public async Task End_AfterARefusedBatch_ShouldReadNone()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "Open comment");
        var batch = await (await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [comment], null))).ReadAsync<DesignBatchDto>();
        await ScalarAsync<int>("WITH b AS (UPDATE design_batch SET state = 'refused', detail = 'Not that.' WHERE id = @id RETURNING id) SELECT count(*)::int FROM b", new { id = batch.Id });
        (await AgentOfAsync(name))!.State.ShouldBe(DesignSessionState.Refused);

        using var end = await Api.PostJsonAsync(EndUrl, new DesignSessionEndRequest(name));

        end.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AgentOfAsync(name))!.State.ShouldBe(DesignSessionState.None);
    }

    [Test]
    public async Task AgentSection_WhenAFailedBatchHasTheEndDetailButEndDidNotRun_ShouldStillReadFailed()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "Open comment");
        var batch = await (await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [comment], null))).ReadAsync<DesignBatchDto>();
        await ScalarAsync<int>(
            "WITH b AS (UPDATE design_batch SET state = 'failed', detail = 'The session was ended.', finished_at = now() WHERE id = @id RETURNING id) SELECT count(*)::int FROM b", new { id = batch.Id });
        Sessions.LiveSessionId = null;

        (await AgentOfAsync(name))!.State.ShouldBe(DesignSessionState.Failed);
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
        var batch = await first.ReadAsync<DesignBatchDto>();

        using var end = await Api.PostJsonAsync(EndUrl, new DesignSessionEndRequest(name));

        end.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Sessions.Ended.ShouldHaveSingleItem().DesignName.ShouldBe(name);
        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE id = @id", new { id = batch.Id })).ShouldBe("failed");
        var agent = await AgentOfAsync(name);
        agent.ShouldNotBeNull();
        // C1: None means "no session yet or it was ended"; the ended batch itself still reads failed.
        agent.State.ShouldBe(DesignSessionState.None);
        agent.Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Failed);
        // A fresh session starts with nothing in its head: the next batch offers every answer and every open comment.
        agent.NextBatch.ShouldBe([answer, comment], ignoreOrder: true);
    }

    [Test]
    public async Task AgentSection_WhenTheConnectionIsArchived_ShouldBeNull()
    {
        var (name, _) = await ArrangeDesignAsync();
        await SetConnectionAsync(true, archived: true);
        try
        {
            (await AgentOfAsync(name)).ShouldBeNull();
        }
        finally
        {
            await SetConnectionAsync(true);
        }
    }

    [Test]
    public async Task AgentSection_WhenAReplyOutlivesItsArchivedParent_ShouldStillRead()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var parent = await AddCommentAsync(name, attachment, "Parent");
        await AddReplyAsync(name, attachment, parent, "Reply");
        await ScalarAsync<int>("WITH c AS (UPDATE design_comment SET archived_at = now() WHERE id = @parent RETURNING 1) SELECT count(*)::int FROM c", new { parent });

        (await AgentOfAsync(name)).ShouldNotBeNull();
    }

    [Test]
    public async Task AgentSection_WhenASendingBatchHasNoSessionForAMinute_ShouldReadItAsFailedWithItsItemsUnsent()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var comment = await AddCommentAsync(name, attachment, "Stuck");
        var batch = await InsertBatchAsync(name, attachment, "sending", null, TimeSpan.FromMinutes(2), comment);

        var agent = await AgentOfAsync(name);

        agent.ShouldNotBeNull();
        agent.Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Failed);
        (await ScalarAsync<bool>("SELECT batch_id IS NULL FROM design_comment WHERE id = @comment", new { comment })).ShouldBeTrue();
        batch.ShouldBe(agent.Batches[0].Id);
    }

    [Test]
    public async Task AgentSection_WhenASendingBatchIsWithinTheMinute_ShouldLeaveItSending()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var comment = await AddCommentAsync(name, attachment, "Starting");
        await InsertBatchAsync(name, attachment, "sending", null, TimeSpan.FromSeconds(10), comment);

        var agent = await AgentOfAsync(name);

        agent.ShouldNotBeNull();
        agent.Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Sending);
        (await ScalarAsync<bool>("SELECT batch_id IS NOT NULL FROM design_comment WHERE id = @comment", new { comment })).ShouldBeTrue();
    }

    [Test]
    public async Task AgentSection_WhenTheBatchWentWorkingAfterTheSettleRead_ShouldLeaveItWorking()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var session = await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "Racing");
        var batch = await InsertBatchAsync(name, attachment, "sending", null, TimeSpan.FromMinutes(5), comment);
        // The settle has read the batch as sending with no session and is asking whether a session is live; meanwhile the send finishes and the batch goes working.
        Sessions.OnLive = () => ScalarAsync<int>(
            "WITH b AS (UPDATE design_batch SET state = 'working', agent_session_id = @session WHERE id = @batch RETURNING 1) SELECT count(*)::int FROM b", new { session, batch });

        var agent = await AgentOfAsync(name);

        agent.ShouldNotBeNull();
        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE id = @batch", new { batch })).ShouldBe("working");
        (await ScalarAsync<bool>("SELECT batch_id IS NOT NULL FROM design_comment WHERE id = @comment", new { comment })).ShouldBeTrue();
    }

    [Test]
    public async Task Page_WhenABatchIsStale_ShouldReadItsItemsAsUnsentOnTheSameGet()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var session = await QueueSessionAsync(name);
        await EndSessionRowAsync(session);
        var answer = await AddAnswerAsync(name, attachment, "Stale answer");
        var comment = await AddCommentAsync(name, attachment, "Stale comment");
        await InsertBatchAsync(name, attachment, "working", session, TimeSpan.FromMinutes(5), answer, comment);

        var page = await Api.GetAsync<DesignReviewDto>(ReviewUrl(name));

        page.Agent.ShouldNotBeNull().Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Failed);
        page.Comments.Single(c => c.Id == comment).Sent.ShouldBeFalse();
        page.Agent.NextBatch.ShouldBe([answer, comment], ignoreOrder: true);
    }

    [Test]
    public async Task AgentSection_ShouldReadEachBatchsDesignVersionNotItsOrdinal()
    {
        var (name, first) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var second = Guid.NewGuid();
        await using (var connection = await OpenDatabaseAsync())
        {
            await Dapper.SqlMapper.ExecuteAsync(
                connection, "UPDATE attachment SET archived_at = now() WHERE id = @first", new { first });
            await Dapper.SqlMapper.ExecuteAsync(
                connection,
                """
                INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, design)
                SELECT @second, @item, @name, 'text/html', 1, storage_ref, @user, now() + interval '1 second', true FROM attachment WHERE id = @first
                """,
                new { first, second, item = SeedIds.DesignReview.Feature, name, user = SeedIds.Users.Joel });
        }

        var comment = await AddCommentAsync(name, second, "On version two");
        using var sent = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [comment], null));
        var batch = await sent.ReadAsync<DesignBatchDto>();

        // The batch is the design's first, about its second version.
        batch.Version.ShouldBe(2);
        (await AgentOfAsync(name))!.Batches.ShouldHaveSingleItem().Version.ShouldBe(2);
    }

    [Test]
    public async Task End_AfterAReturnedBatch_ShouldOfferTheSettledAnswersAndEveryOpenCommentAgain()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        var session = await QueueSessionAsync(name);
        var answer = await AddAnswerAsync(name, attachment, "Settled label");
        var comment = await AddCommentAsync(name, attachment, "Open comment");
        using var first = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [answer, comment], null));
        var firstBatch = await first.ReadAsync<DesignBatchDto>();
        await ReturnBatchAsync(firstBatch.Id);
        using var end = await Api.PostJsonAsync(EndUrl, new DesignSessionEndRequest(name));
        await EndSessionRowAsync(session);
        (await AgentOfAsync(name))!.NextBatch.ShouldBe([answer, comment], ignoreOrder: true);
        var next = await QueueSessionAsync(name);
        using var second = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [answer, comment], null));
        var secondBatch = await second.ReadAsync<DesignBatchDto>();

        secondBatch.State.ShouldBe(DesignBatchState.Working);
        Sessions.Sent[1].PromptText.ShouldContain("Settled label");
        Sessions.Sent[1].PromptText.ShouldContain("Open comment");
        // The items keep the batch they first went in.
        (await ScalarAsync<Guid>("SELECT batch_id FROM design_answer WHERE id = @answer", new { answer })).ShouldBe(firstBatch.Id);
        (await ScalarAsync<Guid>("SELECT batch_id FROM design_comment WHERE id = @comment", new { comment })).ShouldBe(firstBatch.Id);
        (await ScalarAsync<Guid>("SELECT agent_session_id FROM design_batch WHERE id = @id", new { id = secondBatch.Id })).ShouldBe(next);
    }

    [Test]
    public async Task Send_WithALiveSession_ShouldNotSendAnswersOrRepliesAgainButMayRepeatAnOpenComment()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await SetConnectionAsync(true);
        await QueueSessionAsync(name);
        var answer = await AddAnswerAsync(name, attachment, "Settled label");
        var comment = await AddCommentAsync(name, attachment, "Open comment");
        var reply = await AddReplyAsync(name, attachment, comment, "A person's reply");
        using var first = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [answer, comment, reply], null));
        await ReturnBatchAsync((await first.ReadAsync<DesignBatchDto>()).Id);

        using var second = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, [answer, comment, reply], null));
        await second.ReadAsync<DesignBatchDto>();

        var text = Sessions.Sent[1].PromptText;
        text.ShouldNotContain("Settled label");
        text.ShouldContain($"<comment id=\"{comment}\"");
        text.ShouldContain($"<reply id=\"{reply}\"");
        // The reply is there as the thread's context, not as a new item.
        System.Text.RegularExpressions.Regex.IsMatch(text, $"<reply id=\"{reply}\"[^>]*new=\"false\"").ShouldBeTrue();
    }
}
