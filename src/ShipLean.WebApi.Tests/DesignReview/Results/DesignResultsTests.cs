using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// What the agent's turn does to the design's batch (C5, D17): the reply block, a refusal block, a turn with neither, and a failed session. The session's activities arrive through IAgentReports
// as the relay posts them.
[TestFixture]
[NonParallelizable]
public class DesignResultsTests : DesignResultsFixture
{
    private const string Refusal = """```shiplean-design-refusal{NL}{"reason":"notAllowed","message":"You are not allowed to use the design agent."}{NL}```""";

    private static string RefusalText => Refusal.Replace("{NL}", "\n", StringComparison.Ordinal);

    private Task<int> FeatureCommentsAsync() => ScalarAsync<int>("SELECT count(*)::int FROM comment WHERE work_item_id = @item", new { item = SeedIds.DesignReview.Feature });

    [Test]
    public async Task Elicitation_WithAReplyBlock_ShouldReplyAndResolveChangedComments()
    {
        var working = await StartWorkingAsync();
        var (changed, unchanged) = (working.Comments[0], working.Comments[1]);
        using var upload = await UploadAsync(working.Token);
        var returned = (await BatchRowAsync(working.Batch.Id)).ReturnedAttachmentId.ShouldNotBeNull();

        await ReportAsync(working.Session, "elicitation", ReplyBlock((changed, true, "Made it say Project."), (unchanged, false, "Which colour do you want?")));

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("returned");
        done.Detail.ShouldBeNull();
        var reply = (await RepliesAsync(changed)).ShouldHaveSingleItem();
        reply.Body.ShouldBe("Made it say Project.");
        reply.ByAgent.ShouldBeTrue();
        reply.AuthorId.ShouldBeNull();
        reply.BatchId.ShouldBe(working.Batch.Id);
        reply.AttachmentId.ShouldBe(returned);
        var resolved = await CommentRowAsync(changed);
        resolved.Resolved.ShouldBeTrue();
        resolved.ResolvedByAgent.ShouldBeTrue();
        resolved.ResolvedBy.ShouldBeNull();
        resolved.ResolvedIn.ShouldBe(returned);
        (await RepliesAsync(unchanged)).ShouldHaveSingleItem().Body.ShouldBe("Which colour do you want?");
        (await CommentRowAsync(unchanged)).Resolved.ShouldBeFalse();
        (await SessionStateAsync(working.Session)).ShouldBe("inputRequired");
    }

    [Test]
    public async Task Elicitation_WithAReplyBlockAndNoReturnedVersion_ShouldResolveInTheLiveVersion()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "elicitation", ReplyBlock((working.Comments[0], true, "Already like that.")));

        var resolved = await CommentRowAsync(working.Comments[0]);
        resolved.Resolved.ShouldBeTrue();
        resolved.ResolvedIn.ShouldBe(working.Attachment);
        (await BatchRowAsync(working.Batch.Id)).ReturnedAttachmentId.ShouldBeNull();
    }

    [Test]
    public async Task Elicitation_WithAReplyBlock_ShouldMakeTheRepliesReadAsSentAndNotOfferThemAgain()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "elicitation", ReplyBlock((working.Comments[0], false, "Question back.")));

        var page = await Api.GetAsync<DesignReviewDto>(ReviewUrl(working.Name));
        page.Agent.ShouldNotBeNull().NextBatch.ShouldNotContain(working.Comments[0]);
        page.Agent.Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Returned);
        (await RepliesAsync(working.Comments[0])).ShouldHaveSingleItem().BatchId.ShouldBe(working.Batch.Id);
    }

    [Test]
    public async Task Elicitation_WithAReplyForAResentComment_ShouldAcceptItAndStampTheBatchItAnswers()
    {
        var first = await StartWorkingAsync(1);
        await ReportAsync(first.Session, "elicitation", ReplyBlock((first.Comments[0], false, "First answer.")));
        var added = await AddCommentAsync(first.Name, first.Attachment, "Second comment");
        var second = await SendAsync(first.Name, [first.Comments[0], added]);

        await ReportAsync(first.Session, "elicitation", ReplyBlock((first.Comments[0], true, "Done now."), (added, false, "Not sure.")));

        (await CommentRowAsync(first.Comments[0])).BatchId.ShouldBe(first.Batch.Id);
        var replies = await RepliesAsync(first.Comments[0]);
        replies.Select(r => r.Body).ShouldBe(["First answer.", "Done now."]);
        replies[1].BatchId.ShouldBe(second.Id);
        (await CommentRowAsync(first.Comments[0])).Resolved.ShouldBeTrue();
        (await RepliesAsync(added)).ShouldHaveSingleItem().BatchId.ShouldBe(second.Id);
    }

    [Test]
    public async Task Elicitation_WithAReplyForACommentThatWasNeverSent_ShouldNotStoreIt()
    {
        var working = await StartWorkingAsync(1);
        var unsent = await AddCommentAsync(working.Name, working.Attachment, "Written after the batch");

        await ReportAsync(working.Session, "elicitation", ReplyBlock((working.Comments[0], false, "Kept."), (unsent, true, "Never offered.")));

        (await RepliesAsync(unsent)).ShouldBeEmpty();
        (await CommentRowAsync(unsent)).Resolved.ShouldBeFalse();
        (await RepliesAsync(working.Comments[0])).ShouldHaveSingleItem();
        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("returned");
        done.Detail.ShouldNotBeNull().ShouldContain("not in this batch");
    }

    [Test]
    public async Task Elicitation_WithoutABlock_ShouldMarkTheBatchFailedAndKeepTheSessionWaiting()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "elicitation", "I looked at it but forgot the block.");

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("failed");
        done.Detail.ShouldNotBeNull().ShouldContain("shiplean-design-reply");
        (await CommentRowAsync(working.Comments[0])).BatchId.ShouldBeNull();
        (await SessionStateAsync(working.Session)).ShouldBe("inputRequired");
        (await RepliesAsync(working.Comments[0])).ShouldBeEmpty();
    }

    [Test]
    public async Task Elicitation_WithInvalidJson_ShouldMarkTheBatchFailedWithTheReason()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "elicitation", "```shiplean-design-reply\n{\"replies\":[{\n```");

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("failed");
        done.Detail.ShouldNotBeNull().ShouldContain("not valid JSON");
    }

    [Test]
    public async Task Elicitation_WithARefusal_ShouldMarkTheBatchRefusedAndItsItemsUnsent()
    {
        var working = await StartWorkingAsync();

        await ReportAsync(working.Session, "elicitation", RefusalText);

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("refused");
        done.Detail.ShouldBe("You are not allowed to use the design agent.");
        foreach (var comment in working.Comments)
        {
            (await CommentRowAsync(comment)).BatchId.ShouldBeNull();
        }

        (await SessionStateAsync(working.Session)).ShouldBe("inputRequired");
        var page = await Api.GetAsync<DesignReviewDto>(ReviewUrl(working.Name));
        page.Agent.ShouldNotBeNull().Batches.ShouldHaveSingleItem().State.ShouldBe(DesignBatchState.Refused);
        page.Agent.NextBatch.ShouldBe(working.Comments, ignoreOrder: true);
    }

    [Test]
    public async Task Error_WithARefusal_ShouldMarkTheBatchRefused()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "error", RefusalText);

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("refused");
        done.Detail.ShouldBe("You are not allowed to use the design agent.");
        (await CommentRowAsync(working.Comments[0])).BatchId.ShouldBeNull();
        (await SessionStateAsync(working.Session)).ShouldBe("failed");
    }

    [Test]
    public async Task Error_WithoutARefusal_ShouldMarkTheBatchFailedWithTheMessage()
    {
        var working = await StartWorkingAsync(1);

        await ReportAsync(working.Session, "error", "Claude exited with code 1.");

        var done = await BatchRowAsync(working.Batch.Id);
        done.State.ShouldBe("failed");
        done.Detail.ShouldNotBeNull().ShouldContain("Claude exited with code 1.");
        (await CommentRowAsync(working.Comments[0])).BatchId.ShouldBeNull();
    }

    [Test]
    public async Task Activity_OfADesignSession_ShouldNotPostOnTheFeature()
    {
        var working = await StartWorkingAsync(1);
        var before = await FeatureCommentsAsync();

        await ReportAsync(working.Session, "elicitation", ReplyBlock((working.Comments[0], false, "Question back.")));
        await ReportAsync(working.Session, "error", "It broke.");

        (await FeatureCommentsAsync()).ShouldBe(before);
    }

    [Test]
    public async Task Elicitation_WhenNoBatchIsWorking_ShouldStoreNothing()
    {
        var working = await StartWorkingAsync(1);
        await ReturnBatchAsync(working.Batch.Id);

        await ReportAsync(working.Session, "elicitation", ReplyBlock((working.Comments[0], true, "Late.")));

        (await RepliesAsync(working.Comments[0])).ShouldBeEmpty();
        (await CommentRowAsync(working.Comments[0])).Resolved.ShouldBeFalse();
    }
}
