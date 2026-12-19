using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// reply_to_design as Joel on SHIP-104's seeded design (SHIP has design review on); a comment of its own is added so the seeded one stays as it is.
[TestFixture]
public class ReplyToDesignToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private async Task<Guid> AddCommentAsync()
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, author_id, body, selector, quote, snippet, created_at)
            VALUES (@id, @item, 'review.html', @page, @user, 'Change it', '#opt-card', 'Team', '<div></div>', now())
            """,
            new { id, item = SeedIds.DesignReview.Feature, page = SeedIds.DesignReview.Page, user = SeedIds.Users.Joel });
        return id;
    }

    [Test]
    public async Task ReplyToDesign_WithAChangedReply_ShouldReplyAsTheAgentAndResolveInTheLiveVersion()
    {
        var comment = await AddCommentAsync();

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "reply_to_design", $$"""{"feature":"ship-104","name":"review.html","replies":[{"comment":"{{comment}}","changed":true,"reply":"Done."}]}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("replied").GetInt32().ShouldBe(1);
        reply.Structured().GetProperty("resolved").GetInt32().ShouldBe(1);
        await using var connection = await OpenDatabaseAsync();
        var row = await connection.QuerySingleAsync<(bool Resolved, bool ByAgent, Guid? In)>(
            "SELECT resolved_at IS NOT NULL, resolved_by_agent, resolved_in_attachment_id FROM design_comment WHERE id = @comment", new { comment });
        row.ShouldBe((true, true, SeedIds.DesignReview.Page));
        (await connection.ExecuteScalarAsync<bool>("SELECT by_agent AND author_id IS NULL FROM design_comment WHERE parent_id = @comment", new { comment })).ShouldBeTrue();
    }

    [Test]
    public async Task ReplyToDesign_WithACommentThatIsNotOnTheDesign_ShouldRefuseAndStoreNothing()
    {
        var comment = await AddCommentAsync();

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "reply_to_design", $$"""{"feature":"SHIP-104","name":"review.html","replies":[{"comment":"{{comment}}","changed":false,"reply":"Kept."},{"comment":"{{Guid.NewGuid()}}","changed":true,"reply":"Who?"}]}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        await using var connection = await OpenDatabaseAsync();
        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM design_comment WHERE parent_id = @comment", new { comment })).ShouldBe(0);
    }
}
