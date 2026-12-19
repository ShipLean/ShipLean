using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// PUT api/uploads/design?token= (C5): one use, only while the design has a batch working, HTML only, within the size limit, named from the token, attributed to the agent.
[TestFixture]
[NonParallelizable]
public class DesignUploadTests : DesignResultsFixture
{
    private async Task<string> IssueAsync(TransferKind kind, string name)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<ITransferTokens>().IssueAsync(
            new NewTransfer(kind, SeedIds.DesignReview.Feature, null, name, "text/html", SeedIds.Users.Joel, null, "Design agent", TimeSpan.FromHours(24), Design: true));
        return issued.Token;
    }

    [Test]
    public async Task Upload_WithItsToken_ShouldStoreTheNextVersionMarkedAsADesign()
    {
        var working = await StartWorkingAsync();

        using var response = await UploadAsync(working.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = await response.ReadAsync<AttachmentDto>();
        stored.Name.ShouldBe(working.Name);
        stored.Design.ShouldBeTrue();
        stored.Id.ShouldNotBe(working.Attachment);
        await using var connection = await OpenDatabaseAsync();
        var row = await connection.QuerySingleAsync<(Guid? UploadedBy, string? AgentName, string? Via)>(
            "SELECT uploaded_by, agent_name, uploaded_via FROM attachment WHERE id = @id", new { id = stored.Id });
        row.UploadedBy.ShouldBeNull();
        row.AgentName.ShouldBe("Design agent");
        row.Via.ShouldBe("design_upload");
        (await BatchRowAsync(working.Batch.Id)).ReturnedAttachmentId.ShouldBe(stored.Id);
    }

    [Test]
    public async Task Upload_ShouldNumberTheVersionAndTheBatchsReturnedVersionTheSameWay()
    {
        var working = await StartWorkingAsync();

        using var response = await UploadAsync(working.Token);
        var stored = await response.ReadAsync<AttachmentDto>();

        var page = await Api.GetAsync<DesignReviewDto>(ReviewUrl(working.Name));
        page.Design.AttachmentId.ShouldBe(stored.Id);
        page.Design.Version.ShouldBe(2);
        page.Design.Versions.ShouldBe(2);
        page.Design.UploadedBy.ShouldBe("Design agent");
        var batch = page.Agent.ShouldNotBeNull().Batches.ShouldHaveSingleItem();
        batch.State.ShouldBe(DesignBatchState.Working);
        batch.ReturnedVersion.ShouldBe(2);
        batch.Version.ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTheTokenWasUsed_ShouldRefuse()
    {
        var working = await StartWorkingAsync();
        (await UploadAsync(working.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var second = await UploadAsync(working.Token);

        (await ApiClient.ReadApiErrorAsync(second, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Upload_WhenNoBatchIsWorking_ShouldRefuse()
    {
        var (name, _) = await ArrangeDesignAsync();
        var token = await IssueAsync(TransferKind.DesignUpload, name);

        using var response = await UploadAsync(token);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldContain("no batch with the agent");
        (await ScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE work_item_id = @item AND name = @name", new { item = SeedIds.DesignReview.Feature, name })).ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTheBatchHasReturned_ShouldRefuse()
    {
        var working = await StartWorkingAsync();
        await ReturnBatchAsync(working.Batch.Id);

        using var response = await UploadAsync(working.Token);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldContain("no batch with the agent");
    }

    [TestCase("not html at all")]
    [TestCase("\0PNG binary <html>")]
    public async Task Upload_WhenNotHtml_ShouldRefuseAndGiveTheTokenBack(string body)
    {
        var working = await StartWorkingAsync();

        using var response = await UploadAsync(working.Token, System.Text.Encoding.UTF8.GetBytes(body));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldBe("The design must be a UTF-8 HTML page.");
        (await UploadAsync(working.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Upload_WhenTooLarge_ShouldRefuse()
    {
        var working = await StartWorkingAsync();
        var big = System.Text.Encoding.UTF8.GetBytes("<html>" + new string('x', (int)FileLimit) + "</html>");

        using var response = await UploadAsync(working.Token, big);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldContain("at most");
        (await ScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE work_item_id = @item AND name = @name", new { item = SeedIds.DesignReview.Feature, name = working.Name })).ShouldBe(1);
    }

    [Test]
    public async Task Upload_WithAnotherKindOfToken_ShouldRefuse()
    {
        var working = await StartWorkingAsync();
        var other = await IssueAsync(TransferKind.Upload, working.Name);

        using var response = await UploadAsync(other);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Upload_WithAnOlderBatchsToken_ShouldRefuse()
    {
        var first = await StartWorkingAsync();
        await ReturnBatchAsync(first.Batch.Id);
        var comment = await AddCommentAsync(first.Name, first.Attachment, "Another");
        await SendAsync(first.Name, [comment]);
        var newer = UploadTokenOf(Sessions.Sent[^1].PromptText);

        using var older = await UploadAsync(first.Token);
        using var current = await UploadAsync(newer);

        (await ApiClient.ReadApiErrorAsync(older, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        current.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // End, then Send again, between the pre-check and the commit: the old session's link must not land on the new batch.
    private async Task EndAndSendAgainAsync(Working working)
    {
        using var end = await Api.PostJsonAsync(EndUrl, new DesignSessionEndRequest(working.Name));
        end.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await EndSessionRowAsync(working.Session);
        await QueueSessionAsync(working.Name);
        await SendAsync(working.Name, working.Comments);
    }

    [Test]
    public async Task Upload_WhenANewerBatchStartedDuringTheUpload_ShouldRefuseAndStoreNothing()
    {
        var working = await StartWorkingAsync();
        StageHook.BeforeStage = () => EndAndSendAgainAsync(working);

        using var response = await UploadAsync(working.Token);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldContain("no batch with the agent");
        (await ScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE work_item_id = @item AND name = @name", new { item = SeedIds.DesignReview.Feature, name = working.Name })).ShouldBe(1);
        (await ScalarAsync<int>("SELECT count(*)::int FROM design_batch WHERE work_item_id = @item AND design_name = @name AND state = 'working' AND returned_attachment_id IS NOT NULL", new { item = SeedIds.DesignReview.Feature, name = working.Name })).ShouldBe(0);
    }

    [Test]
    public async Task Upload_WhenTheCommitFailsForAReasonAboutNoBatch_ShouldGiveTheTokenBackWhileTheBatchIsWorking()
    {
        var working = await StartWorkingAsync();
        StageHook.BeforeCommit = () => throw new IOException("The attachment store is full.");

        using var first = await UploadAsync(working.Token);
        using var again = await UploadAsync(working.Token);

        first.IsSuccessStatusCode.ShouldBeFalse();
        ShouldBeHtmlOk(again);
    }

    [Test]
    public async Task Upload_WhenTheCommitStoredButAPostCommitStepThrew_ShouldNotGiveTheTokenBack()
    {
        var working = await StartWorkingAsync();
        StageHook.AfterCommit = () => throw new IOException("The publish failed after the commit.");

        using var first = await UploadAsync(working.Token);
        using var again = await UploadAsync(working.Token);

        first.IsSuccessStatusCode.ShouldBeFalse();
        (await ApiClient.ReadApiErrorAsync(again, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE work_item_id = @item AND name = @name", new { item = SeedIds.DesignReview.Feature, name = working.Name })).ShouldBe(2);
    }

    [Test]
    public async Task Upload_WhenRefusedAfterANewerBatch_ShouldNotGiveTheTokenBack()
    {
        var working = await StartWorkingAsync();
        StageHook.BeforeStage = async () =>
        {
            await EndAndSendAgainAsync(working);
            throw new IOException("The connection was closed.");
        };

        using var first = await UploadAsync(working.Token);
        using var again = await UploadAsync(working.Token);

        first.IsSuccessStatusCode.ShouldBeFalse();
        (await ApiClient.ReadApiErrorAsync(again, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Upload_ShouldTakeTheNameFromTheTokenOnly()
    {
        var working = await StartWorkingAsync();

        using var response = await Client.PutAsync($"api/uploads/design?token={Uri.EscapeDataString(working.Token)}&name=review.html", new StringContent(Html));

        (await response.ReadAsync<AttachmentDto>()).Name.ShouldBe(working.Name);
    }
}
