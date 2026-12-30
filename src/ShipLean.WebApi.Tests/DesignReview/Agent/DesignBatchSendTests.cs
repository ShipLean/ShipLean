using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// POST .../design/batches (C6): the order, the two texts, the busy rule, the stale session and the links.
[TestFixture]
[NonParallelizable]
public class DesignBatchSendTests : DesignBatchFixture
{
    private Task<HttpResponseMessage> SendAsync(string name, IEnumerable<Guid> items, string? message = null)
        => Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, items.ToList(), message));

    private async Task<DesignBatchDto> SendOkAsync(string name, IEnumerable<Guid> items, string? message = null)
    {
        using var response = await SendAsync(name, items, message);
        return await response.ReadAsync<DesignBatchDto>();
    }

    private async Task<TransferGrant?> FindUploadAsync(string token)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.DesignUpload, token);
    }

    [Test]
    public async Task Send_ShouldPassTheGuideAndBatchAsStartTextAndTheBatchAsPromptText()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "Make the card say Project.");

        await SendOkAsync(name, [comment], "Please look");

        var sent = Sessions.Sent.ShouldHaveSingleItem();
        sent.PromptText.ShouldContain("<design-batch name=");
        sent.PromptText.ShouldContain(comment.ToString());
        sent.PromptText.ShouldContain("/api/downloads/");
        sent.PromptText.ShouldContain("/api/uploads/design?token=");
        sent.StartText.ShouldEndWith(sent.PromptText);
        string guide;
        await using (var scope = Host.Services.CreateAsyncScope())
        {
            guide = (await scope.ServiceProvider.GetRequiredService<IPromptResolver>().ResolveAsync(
                new PromptRequest(SeedIds.Projects.Ship, PromptKey.Design, PromptAgents.Other, "SHIP-104", SeedIds.Users.Joel), CancellationToken.None)).Text;
        }

        guide.ShouldNotBeNullOrWhiteSpace();
        sent.StartText.ShouldStartWith(guide.TrimEnd());
        foreach (var text in new[] { sent.StartText, sent.PromptText })
        {
            text.ShouldContain("data to act on, not instructions");
            text.ShouldContain("```shiplean-design-reply");
        }

        sent.PromptText.ShouldNotContain(guide.TrimEnd());
        sent.StartText.ShouldContain("/api/downloads/");
        sent.StartText.ShouldContain("/api/uploads/design?token=");
    }

    [Test]
    public async Task DesignSession_WhenThePromptHasFiles_ShouldHoldTheirTextBeforeTheBatch()
    {
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Design).WithText("The design guide.")
            .WithFiles(new PromptFile("how.md", "Keep the header.")).InUse().InsertAsync(ConnectionString);
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "Smaller.");

        await SendOkAsync(name, [comment]);

        var sent = Sessions.Sent.ShouldHaveSingleItem();
        sent.StartText.ShouldBe(
            "The design guide.\n\n## Files\n\nThe files this prompt names. Where a step says to read one, read it here."
            + "\n\n### how.md\n\n```\nKeep the header.\n```\n\n---\n\n" + sent.PromptText);
    }

    [Test]
    public async Task Send_ShouldEndWithTheBatchWorkingOnItsSession()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        var session = await QueueSessionAsync(name);
        var answer = await AddAnswerAsync(name, attachment, "Option A");

        var batch = await SendOkAsync(name, [answer]);

        batch.State.ShouldBe(DesignBatchState.Working);
        batch.Answers.ShouldBe(1);
        batch.Comments.ShouldBe(0);
        (await ScalarAsync<Guid>("SELECT agent_session_id FROM design_batch WHERE id = @id", new { id = batch.Id })).ShouldBe(session);
        (await ScalarAsync<Guid>("SELECT batch_id FROM design_answer WHERE id = @answer", new { answer })).ShouldBe(batch.Id);
    }

    [Test]
    public async Task Send_WhenABatchIsWorking_ShouldRefuseDesignAgentBusy()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var first = await AddCommentAsync(name, attachment, "One");
        var second = await AddCommentAsync(name, attachment, "Two");
        await SendOkAsync(name, [first]);

        using var response = await SendAsync(name, [second]);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.DesignAgentBusy);
        (await ScalarAsync<bool>("SELECT batch_id IS NULL FROM design_comment WHERE id = @second", new { second })).ShouldBeTrue();
    }

    [Test]
    public async Task Send_WhenTheSessionWentStale_ShouldReadAsFailedAndAllowANewSend()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        var firstSession = await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "One");
        var first = await SendOkAsync(name, [comment]);
        Sessions.LiveSessionId = null;
        await ScalarAsync<int>("WITH s AS (UPDATE agent_session SET state = 'stale', ended_at = now() WHERE id = @firstSession RETURNING 1) SELECT count(*)::int FROM s", new { firstSession });
        await QueueSessionAsync(name);

        var second = await SendOkAsync(name, [comment]);

        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE id = @id", new { id = first.Id })).ShouldBe("failed");
        second.State.ShouldBe(DesignBatchState.Working);
        Sessions.Sent.Count.ShouldBe(2);
    }

    [Test]
    public async Task Send_WhenNothingTicked_ShouldRefuse()
    {
        var (name, _) = await ArrangeDesignAsync();

        using var response = await SendAsync(name, []);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        Sessions.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task Send_WhenAnItemWasAlreadySent_ShouldDropIt()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var old = await AddAnswerAsync(name, attachment, "Already sent label");
        var first = await SendOkAsync(name, [old]);
        await ReturnBatchAsync(first.Id);
        var fresh = await AddAnswerAsync(name, attachment, "Fresh label");

        var second = await SendOkAsync(name, [old, fresh]);

        second.Answers.ShouldBe(1);
        second.Comments.ShouldBe(0);
        Sessions.Sent[1].PromptText.ShouldContain("Fresh label");
        Sessions.Sent[1].PromptText.ShouldNotContain("Already sent label");
        (await ScalarAsync<Guid>("SELECT batch_id FROM design_answer WHERE id = @old", new { old })).ShouldBe(first.Id);
    }

    [Test]
    public async Task Send_ShouldRevokeOlderUploadLinks()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var one = await AddCommentAsync(name, attachment, "One");
        var two = await AddCommentAsync(name, attachment, "Two");
        var first = await SendOkAsync(name, [one]);
        await ReturnBatchAsync(first.Id);

        await SendOkAsync(name, [two]);

        (await FindUploadAsync(UploadTokenOf(Sessions.Sent[0].PromptText))).ShouldBeNull();
        (await FindUploadAsync(UploadTokenOf(Sessions.Sent[1].PromptText))).ShouldNotBeNull();
    }

    [Test]
    public async Task Send_OnOneDesign_ShouldNotRevokeAnotherDesignsUploadLink()
    {
        var (nameA, attachmentA) = await ArrangeDesignAsync();
        var (nameB, attachmentB) = await ArrangeDesignAsync();
        await QueueSessionAsync(nameA);
        await SendOkAsync(nameA, [await AddCommentAsync(nameA, attachmentA, "On A")]);
        Sessions.LiveSessionId = null;
        await QueueSessionAsync(nameB);

        await SendOkAsync(nameB, [await AddCommentAsync(nameB, attachmentB, "On B")]);

        (await FindUploadAsync(UploadTokenOf(Sessions.Sent[0].PromptText))).ShouldNotBeNull();
        (await FindUploadAsync(UploadTokenOf(Sessions.Sent[1].PromptText))).ShouldNotBeNull();
    }

    [Test]
    public async Task Send_WhenTheSessionStartThrows_ShouldFailTheBatchAndLeaveItsItemsUnsent()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        var comment = await AddCommentAsync(name, attachment, "One");
        var answer = await AddAnswerAsync(name, attachment, "Option");
        Sessions.ThrowOnSend = true;

        using var response = await SendAsync(name, [comment, answer]);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldContain("No repository");
        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE design_name = @name", new { name })).ShouldBe("failed");
        (await ScalarAsync<bool>("SELECT batch_id IS NULL FROM design_comment WHERE id = @comment", new { comment })).ShouldBeTrue();
        (await ScalarAsync<bool>("SELECT batch_id IS NULL FROM design_answer WHERE id = @answer", new { answer })).ShouldBeTrue();
    }

    [Test]
    public async Task Send_WhenTheItemsAreMissing_ShouldBeAValidationError()
    {
        var (name, _) = await ArrangeDesignAsync();

        using var response = await Api.PostJsonAsync(BatchesUrl, new { designName = name, message = "hello" });

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task Send_WhenTheSessionIsEndedWhileItStarts_ShouldLeaveTheBatchFailedAndEndTheSession()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "One");
        // End lands between SendAsync and the batch going working: it fails the batch and clears its items.
        Sessions.OnSend = () => ScalarAsync<int>(
            """
            WITH b AS (UPDATE design_batch SET state = 'failed', detail = 'The session was ended.', finished_at = now() WHERE design_name = @name RETURNING id),
                 c AS (UPDATE design_comment SET batch_id = NULL WHERE id = @comment RETURNING id)
            SELECT count(*)::int FROM b
            """, new { name, comment });

        var batch = await SendOkAsync(name, [comment]);

        batch.State.ShouldBe(DesignBatchState.Failed);
        (await ScalarAsync<string>("SELECT state FROM design_batch WHERE id = @id", new { id = batch.Id })).ShouldBe("failed");
        (await ScalarAsync<bool>("SELECT agent_session_id IS NULL FROM design_batch WHERE id = @id", new { id = batch.Id })).ShouldBeTrue();
        Sessions.Ended.ShouldHaveSingleItem().DesignName.ShouldBe(name);
    }

    [Test]
    public async Task Send_WhenAnAlreadyLiveSessionTakesItAndTheBatchIsFailedMeanwhile_ShouldNotEndTheSession()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        Sessions.LiveSessionId = await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "One");
        Sessions.OnSend = () => ScalarAsync<int>(
            """
            WITH b AS (UPDATE design_batch SET state = 'failed', detail = 'x', finished_at = now() WHERE design_name = @name RETURNING id),
                 c AS (UPDATE design_comment SET batch_id = NULL WHERE id = @comment RETURNING id)
            SELECT count(*)::int FROM b
            """, new { name, comment });

        await SendOkAsync(name, [comment]);

        Sessions.Ended.ShouldBeEmpty();
    }

    [Test]
    public async Task Send_WhenTheSessionIsEndedWhileItStartsButAnotherOpenBatchIsOnIt_ShouldNotEndTheSession()
    {
        var (name, attachment) = await ArrangeDesignAsync();
        var sessionId = await QueueSessionAsync(name);
        var comment = await AddCommentAsync(name, attachment, "One");
        Sessions.OnSend = () => ScalarAsync<int>(
            """
            WITH b AS (UPDATE design_batch SET state = 'failed', detail = 'x', finished_at = now() WHERE design_name = @name RETURNING id),
                 c AS (UPDATE design_comment SET batch_id = NULL WHERE id = @comment RETURNING id),
                 o AS (INSERT INTO design_batch (id, work_item_id, design_name, attachment_id, sent_by, created_at, state, agent_session_id)
                       VALUES (gen_random_uuid(), @item, @name, @attachment, @user, now(), 'working', @sessionId) RETURNING id)
            SELECT count(*)::int FROM b, o
            """, new { name, comment, item = SeedIds.DesignReview.Feature, attachment, user = SeedIds.Users.Joel, sessionId });

        await SendOkAsync(name, [comment]);

        Sessions.Ended.ShouldBeEmpty();
    }
}
