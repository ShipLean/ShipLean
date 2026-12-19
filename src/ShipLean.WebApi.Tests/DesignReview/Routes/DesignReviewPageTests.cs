using System.Net;
using Dapper;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Routes;

// GET .../design/reviews/{itemKey}?name= on SHIP-104's seeded design (review.html), SHIP having design review on and no agent connection.
[TestFixture]
[NonParallelizable]
public class DesignReviewPageTests : Answers.DesignAnswerFixture
{
    private static string Url(string name = DesignReviewSweepRows.DesignName)
        => $"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Uri.EscapeDataString(name)}";

    [Test]
    public async Task ReviewPage_WhenNoAgentConnection_ShouldHaveNoAgentSection()
    {
        var withoutConnection = await Api.GetAsync<DesignReviewDto>(Url());
        await using (var connection = await OpenDatabaseAsync())
        {
            var id = Guid.NewGuid();
            await connection.ExecuteAsync(
                """
                INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4, created_at, updated_at)
                VALUES (@id, 'linear-compatible', 'Page test', 'https://relay.example.com/hook', 'x', 'xxxx', @hash, 'xxxx', now(), now())
                """,
                new { id, hash = id.ToByteArray() });
            await connection.ExecuteAsync("UPDATE project SET agent_connection_id = @id WHERE id = @project", new { id, project = SeedIds.Projects.Ship });
        }

        var withConnection = await Api.GetAsync<DesignReviewDto>(Url());

        withoutConnection.Agent.ShouldBeNull();
        withoutConnection.AgentName.ShouldBe("Claude Code");
        withConnection.Agent.ShouldNotBeNull();
        withConnection.Feature.Key.ShouldBe("SHIP-104");
        withConnection.Asks.ShouldNotBeEmpty();
        withConnection.Comments.ShouldNotBeEmpty();
    }

    [Test]
    public async Task ReviewPage_ShouldCountVersionsFromOne()
    {
        var first = await Api.GetAsync<DesignReviewDto>(Url());
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                """
                WITH old AS (UPDATE attachment SET archived_at = now() WHERE id = @page RETURNING *)
                INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, design)
                SELECT gen_random_uuid(), work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, now() + interval '1 minute', true FROM old
                """,
                new { page = SeedIds.DesignReview.Page });
        }

        var second = await Api.GetAsync<DesignReviewDto>(Url());

        (first.Design.Version, first.Design.Versions).ShouldBe((1, 1));
        (second.Design.Version, second.Design.Versions).ShouldBe((2, 2));
        second.Design.AttachmentId.ShouldNotBe(first.Design.AttachmentId);
    }

    [Test]
    public async Task ReviewPage_WhenTheNameIsNotADesign_ShouldBeNotADesign()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at)
                VALUES (gen_random_uuid(), @item, 'plain.html', 'text/html', 1, 'attachments/plain', @user, now())
                """,
                new { item = SeedIds.DesignReview.Feature, user = SeedIds.Users.Joel });
        }

        using var response = await Api.GetAsync(Url("plain.html"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotADesign);
    }

    [Test]
    public async Task ReviewPage_WhenNoSuchName_ShouldBeNotFound()
    {
        using var response = await Api.GetAsync(Url("missing.html"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
