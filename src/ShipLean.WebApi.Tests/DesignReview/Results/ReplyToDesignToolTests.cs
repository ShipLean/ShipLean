using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Events;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Events;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// reply_to_design as Joel on SHIP-104's seeded design (SHIP has design review on); a comment of its own is added so the seeded one stays as it is.
[TestFixture]
public class ReplyToDesignToolTests : McpFixture
{
    private TeeProjectEvents _events = null!;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<IProjectEvents>();
        services.AddSingleton<IProjectEvents>(provider => _events = new TeeProjectEvents(ActivatorUtilities.CreateInstance<InMemoryProjectEvents>(provider)));
    };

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

    [Test]
    public async Task ReplyToDesign_WithACommentOnAnotherDesignOrFeature_ShouldRefuseAndStoreNothing()
    {
        var own = await AddCommentAsync();
        var otherFeature = Guid.NewGuid();
        var otherDesign = Guid.NewGuid();
        await using (var connection = await OpenDatabaseAsync())
        {
            var feature = await connection.ExecuteScalarAsync<Guid>("SELECT id FROM work_item WHERE type = 'feature' AND id <> @item LIMIT 1", new { item = SeedIds.DesignReview.Feature });
            const string insert =
                """
                INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, author_id, body, selector, quote, snippet, created_at)
                VALUES (@id, @item, @name, @page, @user, 'Other', '#x', 'x', '<i></i>', now())
                """;
            await connection.ExecuteAsync(insert, new { id = otherFeature, item = feature, name = "review.html", page = SeedIds.DesignReview.Page, user = SeedIds.Users.Joel });
            await connection.ExecuteAsync(insert, new { id = otherDesign, item = SeedIds.DesignReview.Feature, name = "elsewhere.html", page = SeedIds.DesignReview.Page, user = SeedIds.Users.Joel });
        }

        foreach (var foreign in new[] { otherFeature, otherDesign })
        {
            var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "reply_to_design", $$"""{"feature":"SHIP-104","name":"review.html","replies":[{"comment":"{{own}}","changed":false,"reply":"Kept."},{"comment":"{{foreign}}","changed":true,"reply":"No."}]}""");

            reply.IsToolError().ShouldBeTrue();
        }

        await using var check = await OpenDatabaseAsync();
        (await check.ExecuteScalarAsync<int>("SELECT count(*)::int FROM design_comment WHERE parent_id = ANY(@ids)", new { ids = new[] { own, otherFeature, otherDesign } })).ShouldBe(0);
    }

    [Test]
    public async Task ReplyToDesign_ShouldRaiseTheCommentsEvent()
    {
        var comment = await AddCommentAsync();
        var before = _events.Published.Count;

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "reply_to_design", $$"""{"feature":"SHIP-104","name":"review.html","replies":[{"comment":"{{comment}}","changed":false,"reply":"Kept."}]}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        _events.Published.Skip(before).OfType<DesignReviewChanged>().ShouldContain(e => e.DesignName == "review.html" && e.Change == DesignReviewChange.Comments && e.WorkItemId == SeedIds.DesignReview.Feature);
    }
}
