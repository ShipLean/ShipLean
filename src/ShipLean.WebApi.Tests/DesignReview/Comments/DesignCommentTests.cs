using ShipLean.LocalEnvironment.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.Application.Fakes.Blobs;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.DesignReview.Routes;

namespace ShipLean.WebApi.Tests.DesignReview.Comments;

// The comment routes on SHIP-104's seeded design (review.html, one comment from Joel on #opt-card). The class has its own database, so tests may add versions.
[TestFixture]
[NonParallelizable]
public class DesignCommentTests : ApiFixture
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    private static readonly string Base = $"api/work-items/{SeedIds.DesignReview.Feature}/design/comments";

    private static DesignCommentRequest Request(Guid? attachmentId = null, DesignAnchor? anchor = null, string body = "Make this a Project.")
        => new(DesignReviewSweepRows.DesignName, attachmentId ?? SeedIds.DesignReview.Page, anchor ?? Anchor(), body);

    private static DesignAnchor Anchor(string selector = "main > h1", string? name = "Heading", int? start = 2, int? end = 9, string quote = "<b>Team</b>", string snippet = "<h1 onclick=\"x()\">Team</h1>")
        => new(selector, name, start, end, quote, snippet);

    private async Task<DesignCommentDto> PostAsync(string url, object? body = null)
    {
        using var response = await Api.PostJsonAsync(url, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DesignCommentDto>(JsonSerializerOptions.Web)).ShouldNotBeNull();
    }

    private async Task<DesignReviewDto> ReviewAsync()
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={DesignReviewSweepRows.DesignName}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return (await response.Content.ReadFromJsonAsync<DesignReviewDto>(options)).ShouldNotBeNull();
    }

    private async Task<DesignReviewChanged> NextChangeAsync(Func<Task> act)
    {
        var arrived = new TaskCompletionSource<DesignReviewChanged>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(null, e =>
        {
            if (e is DesignReviewChanged changed)
            {
                arrived.TrySetResult(changed);
            }

            return Task.CompletedTask;
        });

        await act();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var registration = timeout.Token.Register(() => arrived.TrySetCanceled());
        return await arrived.Task;
    }

    private async Task NewVersionAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            WITH old AS (UPDATE attachment SET archived_at = now() WHERE name = 'review.html' AND work_item_id = @feature AND archived_at IS NULL RETURNING *)
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, design)
            SELECT gen_random_uuid(), work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, now() + interval '1 minute', true FROM old
            """,
            new { feature = SeedIds.DesignReview.Feature });
    }

    [Test]
    public async Task Comment_WhenAnchored_ShouldRecordTheAuthorAndAnchor()
    {
        var anchor = Anchor();

        var comment = await PostAsync(Base, Request(anchor: anchor));

        comment.Author.ShouldBe("Joel Dickson");
        comment.ByAgent.ShouldBeFalse();
        comment.AttachmentId.ShouldBe(SeedIds.DesignReview.Page);
        comment.Version.ShouldBe(1);
        comment.Sent.ShouldBeFalse();
        comment.Resolved.ShouldBeNull();
        comment.Anchor.ShouldBe(anchor);
        (await ReviewAsync()).Comments.ShouldContain(c => c.Id == comment.Id && c.Anchor == anchor && c.Body == "Make this a Project.");
    }

    [Test]
    public async Task Comment_ShouldRaiseCommentsChangedAfterCommit()
    {
        var change = await NextChangeAsync(() => PostAsync(Base, Request()));

        change.Change.ShouldBe(DesignReviewChange.Comments);
        change.WorkItemId.ShouldBe(SeedIds.DesignReview.Feature);
        change.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        change.DesignName.ShouldBe(DesignReviewSweepRows.DesignName);
    }

    [Test]
    public async Task Comment_ShouldCountCommentAddedWithByUploader()
    {
        var events = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

        await PostAsync(Base, Request());
        var counted = await events.WaitForAsync(e => e.Name == UsageEventNames.DesignReviewCommentAdded, TimeSpan.FromSeconds(10));

        counted.Properties[UsageProps.ByUploader].ShouldBe(true);
        counted.Properties.Keys.ShouldNotContain("body");
    }

    [Test]
    public async Task Comment_WhenSomeoneElseUploadedTheVersion_ShouldCountByUploaderFalse()
    {
        var events = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        await using var connection = await OpenDatabaseAsync();
        var uploader = await connection.QuerySingleAsync<Guid?>("SELECT uploaded_by FROM attachment WHERE id = @id", new { id = SeedIds.DesignReview.Page });
        await connection.ExecuteAsync("UPDATE attachment SET uploaded_by = NULL WHERE id = @id", new { id = SeedIds.DesignReview.Page });
        try
        {
            await PostAsync(Base, Request());
            var counted = await events.WaitForAsync(e => e.Name == UsageEventNames.DesignReviewCommentAdded && e.Properties[UsageProps.ByUploader].Equals(false), TimeSpan.FromSeconds(10));

            counted.Properties[UsageProps.ByUploader].ShouldBe(false);
        }
        finally
        {
            await connection.ExecuteAsync("UPDATE attachment SET uploaded_by = @uploader WHERE id = @id", new { id = SeedIds.DesignReview.Page, uploader });
        }
    }

    [Test]
    public async Task ReplyResolveReopen_WhenDone_ShouldRaiseCommentsChanged()
    {
        var comment = await PostAsync(Base, Request());

        var reply = await NextChangeAsync(() => PostAsync($"{Base}/{comment.Id}/replies", new DesignReplyRequest("Agreed.")));
        var resolve = await NextChangeAsync(() => PostAsync($"{Base}/{comment.Id}/resolve"));
        var reopen = await NextChangeAsync(() => PostAsync($"{Base}/{comment.Id}/reopen"));

        foreach (var change in new[] { reply, resolve, reopen })
        {
            change.Change.ShouldBe(DesignReviewChange.Comments);
            change.WorkItemId.ShouldBe(SeedIds.DesignReview.Feature);
            change.DesignName.ShouldBe(DesignReviewSweepRows.DesignName);
        }
    }

    [Test]
    public async Task Resolve_WhenAlreadyResolved_ShouldBeAQuietNoOp()
    {
        var comment = await PostAsync(Base, Request());
        var first = await PostAsync($"{Base}/{comment.Id}/resolve");

        var again = await Should.ThrowAsync<TaskCanceledException>(async () => await NextChangeAsync(() => PostAsync($"{Base}/{comment.Id}/resolve")));

        again.ShouldNotBeNull();
        (await PostAsync($"{Base}/{comment.Id}/resolve")).Resolved.ShouldBe(first.Resolved);
    }

    [Test]
    public async Task Comment_WhenTheQuoteIsMissing_ShouldNameTheQuote()
    {
        using var response = await Api.PostJsonAsync(Base, Request(anchor: Anchor() with { Quote = null! }));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Field.ShouldBe("anchor.quote");
        error.Error.ShouldNotContain("at most");
    }

    [Test]
    public async Task Comment_WhenTextStartIsNegative_ShouldRefuse()
    {
        using var response = await Api.PostJsonAsync(Base, Request(anchor: Anchor(start: -1, end: 4)));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("anchor.textStart");
    }

    [TestCase("selector", 1001)]
    [TestCase("name", 201)]
    [TestCase("quote", 501)]
    [TestCase("snippet", 2001)]
    [TestCase("body", 10001)]
    public async Task Comment_WhenTheAnchorIsTooLong_ShouldRefuse(string field, int length)
    {
        var text = new string('x', length);
        var request = field switch
        {
            "selector" => Request(anchor: Anchor(selector: text)),
            "name" => Request(anchor: Anchor(name: text)),
            "quote" => Request(anchor: Anchor(quote: text)),
            "snippet" => Request(anchor: Anchor(snippet: text)),
            _ => Request(body: text),
        };

        using var response = await Api.PostJsonAsync(Base, request);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldNotBeNull().ShouldEndWith(field);
    }

    [Test]
    public async Task Comment_WhenTheSelectorIsEmpty_ShouldRefuse()
    {
        using var response = await Api.PostJsonAsync(Base, Request(anchor: Anchor(selector: "  ")));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("anchor.selector");
    }

    [Test]
    public async Task Comment_WhenTextStartIsAfterTextEnd_ShouldRefuse()
    {
        using var response = await Api.PostJsonAsync(Base, Request(anchor: Anchor(start: 9, end: 2)));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("anchor.textStart");
    }

    [Test]
    public async Task Comment_WhenTheBodyIsEmpty_ShouldRefuse()
    {
        using var response = await Api.PostJsonAsync(Base, Request(body: "   "));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("body");
    }

    [Test]
    public async Task Comment_WhenTheVersionIsNotOfThatDesign_ShouldBeNotFound()
    {
        using var response = await Api.PostJsonAsync(Base, Request(attachmentId: Guid.NewGuid()));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Reply_ShouldAppearUnderItsComment()
    {
        var comment = await PostAsync(Base, Request());

        var replied = await PostAsync($"{Base}/{comment.Id}/replies", new DesignReplyRequest("Agreed."));

        var reply = replied.Replies.ShouldHaveSingleItem();
        (reply.Body, reply.Author, reply.ByAgent).ShouldBe(("Agreed.", "Joel Dickson", false));
        (await ReviewAsync()).Comments.Single(c => c.Id == comment.Id).Replies.ShouldHaveSingleItem().Id.ShouldBe(reply.Id);
        (await ReviewAsync()).Comments.ShouldNotContain(c => c.Id == reply.Id);
    }

    [Test]
    public async Task Reply_WhenTheParentIsAReply_ShouldBeNotFound()
    {
        var comment = await PostAsync(Base, Request());
        var reply = (await PostAsync($"{Base}/{comment.Id}/replies", new DesignReplyRequest("One."))).Replies.Single();

        using var response = await Api.PostJsonAsync($"{Base}/{reply.Id}/replies", new DesignReplyRequest("Two."));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Resolve_ThenReopen_ShouldTrackReopened()
    {
        var events = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        var comment = await PostAsync(Base, Request());

        var resolved = await PostAsync($"{Base}/{comment.Id}/resolve");
        var reopened = await PostAsync($"{Base}/{comment.Id}/reopen");
        var counted = await events.WaitForAsync(e => e.Name == UsageEventNames.DesignReviewCommentReopened && e.Outcome == UsageOutcome.Ok, TimeSpan.FromSeconds(10));

        resolved.Resolved.ShouldNotBeNull().By.ShouldBe("Joel Dickson");
        resolved.Resolved.ByAgent.ShouldBeFalse();
        resolved.Resolved.InVersion.ShouldBe((await ReviewAsync()).Design.Version);
        reopened.Resolved.ShouldBeNull();
        counted.Properties[UsageProps.ResolvedByAgent].ShouldBe(false);
    }

    [Test]
    public async Task Resolve_WhenANewVersionIsLive_ShouldResolveInTheCurrentVersion()
    {
        var comment = await PostAsync(Base, Request(attachmentId: (await ReviewAsync()).Design.AttachmentId));
        await NewVersionAsync();

        var resolved = await PostAsync($"{Base}/{comment.Id}/resolve");

        var current = (await ReviewAsync()).Design.Version;
        resolved.Version.ShouldBe(current - 1);
        resolved.Resolved.ShouldNotBeNull().InVersion.ShouldBe(current);
    }

    [Test]
    public async Task Reopen_WhenNotResolved_ShouldBeAConflict()
    {
        var comment = await PostAsync(Base, Request());

        using var response = await Api.PostJsonAsync($"{Base}/{comment.Id}/reopen");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task Comments_WhenANewVersionArrives_ShouldKeepEveryComment()
    {
        var before = await PostAsync(Base, Request());
        await NewVersionAsync();

        var review = await ReviewAsync();
        var after = await PostAsync(Base, Request(attachmentId: review.Design.AttachmentId));

        review.Design.Version.ShouldBeGreaterThan(1);
        review.Comments.ShouldContain(c => c.Id == SeedIds.DesignReview.Comment && c.Version == 1);
        review.Comments.ShouldContain(c => c.Id == before.Id && c.Version == 1 && c.AttachmentId == SeedIds.DesignReview.Page);
        (await ReviewAsync()).Comments.ShouldContain(c => c.Id == after.Id && c.Version == review.Design.Version);
    }

    [Test]
    public async Task Comment_WhenTheTextHasMarkup_ShouldReturnItAsStoredText()
    {
        var comment = await PostAsync(Base, Request(body: "<img src=x onerror=alert(1)>", anchor: Anchor(quote: "<script>1</script>")));

        (await ReviewAsync()).Comments.Single(c => c.Id == comment.Id).ShouldSatisfyAllConditions(
            c => c.Body.ShouldBe("<img src=x onerror=alert(1)>"),
            c => c.Anchor.Quote.ShouldBe("<script>1</script>"));
    }
}
