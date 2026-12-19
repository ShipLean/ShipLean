using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inbox;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;
using ShipLean.WebApi.Tests.DesignReview.Routes;

namespace ShipLean.WebApi.Tests.DesignReview.Comments;

// An @mention in a design comment or reply reaches the mentioned person's Inbox, on SHIP-104's seeded design. Tom is a member of
// the SHIP project. The class has its own database; each test reads only the mentions its own comment made.
[TestFixture]
[NonParallelizable]
public class DesignMentionTests : ApiFixture
{
    private static readonly string Base = $"api/work-items/{SeedIds.DesignReview.Feature}/design/comments";

    private static DesignCommentRequest Request(string body)
        => new(DesignReviewSweepRows.DesignName, SeedIds.DesignReview.Page, new DesignAnchor("main > h1", "Heading", 2, 9, "Team", "<h1>Team</h1>"), body);

    private static readonly JsonSerializerOptions WithEnums = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<DesignCommentDto> PostAsync(string url, object body)
    {
        using var response = await Api.PostJsonAsync(url, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DesignCommentDto>(JsonSerializerOptions.Web)).ShouldNotBeNull();
    }

    // Tom's Inbox as the phone reads it: GET api/projects/{ship}/inbox, so the registration, InboxReader and the wire shape are exercised.
    private async Task<IReadOnlyList<InboxMentionDto>> TomsMentionsAsync()
    {
        using var response = await Api.ActingAs(TestUser.Of(SeedIds.Users.Tom)).GetAsync($"api/projects/{SeedIds.Projects.Ship}/inbox");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var inbox = (await response.Content.ReadFromJsonAsync<InboxDto>(WithEnums)).ShouldNotBeNull();
        return [.. inbox.Items.Where(i => i.Key == "SHIP-104").SelectMany(i => i.Asks).Where(a => a.Kind == InboxAskKind.Mention).Select(a => a.Mention!)];
    }

    [Test]
    public async Task Comment_WithAMention_ShouldReachTheirInbox()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor which option do you prefer?"));

        var row = (await TomsMentionsAsync()).Single(m => m.CommentId == comment.Id);
        row.Design.ShouldBe(new InboxMentionDesignDto(DesignReviewSweepRows.DesignName, comment.Id));
        row.Excerpt.ShouldBe("@Tom Okafor which option do you prefer?");
    }

    [Test]
    public async Task Reply_WithAMention_ShouldReachTheirInboxOnTheRootThread()
    {
        var root = await PostAsync(Base, Request("A plain comment."));

        var reply = await PostAsync($"{Base}/{root.Id}/replies", new DesignReplyRequest("@Tom Okafor over to you."));

        var replyId = reply.Replies.Single().Id;
        var row = (await TomsMentionsAsync()).Single(m => m.CommentId == replyId);
        row.Design.ShouldBe(new InboxMentionDesignDto(DesignReviewSweepRows.DesignName, root.Id));
    }

    [Test]
    public async Task Comment_NamingTheirAuthor_ShouldMentionNoOne()
    {
        var comment = await PostAsync(Base, Request("@Joel Dickson note to self."));

        await using var connection = await OpenDatabaseAsync();
        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM design_comment_mention WHERE design_comment_id = @id", new { id = comment.Id })).ShouldBe(0);
    }

    [Test]
    public async Task Seen_WhenDesignMention_ShouldMarkItSeenAndLeaveTheInbox()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor please look."));
        var mention = (await TomsMentionsAsync()).Single(m => m.CommentId == comment.Id);

        using var response = await Api.ActingAs(TestUser.Of(SeedIds.Users.Tom)).PostJsonAsync($"api/mentions/{mention.MentionId}/seen");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<string>("SELECT state FROM design_comment_mention WHERE id = @id", new { id = mention.MentionId })).ShouldBe("seen");
        (await TomsMentionsAsync()).ShouldNotContain(r => r.MentionId == mention.MentionId);
    }

    [Test]
    public async Task Reply_WhenDesignMention_ShouldRefuseWithConflict()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor please look."));
        var mention = (await TomsMentionsAsync()).Single(m => m.CommentId == comment.Id);

        using var response = await Api.ActingAs(TestUser.Of(SeedIds.Users.Tom)).PostJsonAsync($"api/mentions/{mention.MentionId}/reply", new MentionReplyRequest("On it."));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<string>("SELECT state FROM design_comment_mention WHERE id = @id", new { id = mention.MentionId })).ShouldBe("open");
    }

    [Test]
    public async Task Mention_WhenDesignReviewIsOff_ShouldStayOutOfTheInbox()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor please look."));
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
        try
        {
            (await TomsMentionsAsync()).ShouldNotContain(r => r.CommentId == comment.Id);
        }
        finally
        {
            await connection.ExecuteAsync("UPDATE project SET design_review_enabled = true WHERE id = @id", new { id = SeedIds.Projects.Ship });
        }

        (await TomsMentionsAsync()).ShouldContain(r => r.CommentId == comment.Id);
    }

    [Test]
    public async Task Mention_WhenDesignIsOff_ShouldStayOutOfTheInbox()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor please look."));
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
        try
        {
            (await TomsMentionsAsync()).ShouldNotContain(r => r.CommentId == comment.Id);
        }
        finally
        {
            await connection.ExecuteAsync("UPDATE project SET design_enabled = true WHERE id = @id", new { id = SeedIds.Projects.Ship });
        }

        (await TomsMentionsAsync()).ShouldContain(r => r.CommentId == comment.Id);
    }

    [Test]
    public async Task Answered_WhenDesignMentionSeen_ShouldListIt()
    {
        var comment = await PostAsync(Base, Request("@Tom Okafor please look."));
        var mention = (await TomsMentionsAsync()).Single(m => m.CommentId == comment.Id);
        using var seen = await Api.ActingAs(TestUser.Of(SeedIds.Users.Tom)).PostJsonAsync($"api/mentions/{mention.MentionId}/seen");
        seen.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var response = await Api.ActingAs(TestUser.Of(SeedIds.Users.Tom)).GetAsync($"api/projects/{SeedIds.Projects.Ship}/inbox/answered");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answered = (await response.Content.ReadFromJsonAsync<AnsweredDto>(WithEnums)).ShouldNotBeNull();
        answered.Rows.ShouldContain(r => r.Key == "SHIP-104" && r.Summary == "Marked seen");
    }
}
