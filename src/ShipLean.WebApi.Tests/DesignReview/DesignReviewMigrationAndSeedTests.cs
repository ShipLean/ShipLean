using System.Text;
using Dapper;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.DesignReview;

// db/migrations/202612191200_design_review.sql and db/seed/0017_ship_design_review.sql: SHIP has design review on, and SHIP-104 has the design review.html.
[TestFixture]
public class DesignReviewMigrationAndSeedTests : ApiFixture
{
    private sealed record SeededDesign(Guid Id, string Name, string ContentType, long SizeBytes, string StorageRef, bool Design, bool ScreenMockup);

    [Test]
    public async Task MigrationAndSeed_WhenApplied_ShouldMarkShip104sDesign()
    {
        await using var connection = await OpenDatabaseAsync();

        var reviewOn = await connection.QueryAsync<(string Key, bool On)>("SELECT key, design_review_enabled FROM project ORDER BY key");
        var design = await connection.QuerySingleAsync<SeededDesign>(
            """
            SELECT id AS Id, name AS Name, content_type AS ContentType, size_bytes AS SizeBytes, storage_ref AS StorageRef, design AS Design, screen_mockup AS ScreenMockup
            FROM attachment WHERE work_item_id = @feature AND design AND archived_at IS NULL
            """,
            new { feature = SeedIds.DesignReview.Feature });
        var asks = await connection.QueryAsync<(string Ref, string State)>(
            """
            SELECT 'D' || number, state FROM decision WHERE work_item_id = @feature
            UNION ALL
            SELECT 'Q' || number, state FROM question WHERE work_item_id = @feature
            ORDER BY 1
            """,
            new { feature = SeedIds.DesignReview.Feature });
        var comment = await connection.QuerySingleAsync<(Guid Attachment, string Selector, string? Name, string Quote, Guid? Parent)>(
            "SELECT attachment_id, selector, anchor_name, quote, parent_id FROM design_comment WHERE id = @id", new { id = SeedIds.DesignReview.Comment });

        reviewOn.Where(p => p.On).Select(p => p.Key).ShouldBe(["SHIP"]);
        (design.Id, design.Name, design.ContentType, design.Design, design.ScreenMockup).ShouldBe((SeedIds.DesignReview.Page, "review.html", "text/html", true, false));
        design.SizeBytes.ShouldBe(Encoding.UTF8.GetByteCount(SeedAttachmentBlobs.Contents[design.StorageRef]));
        asks.ShouldBe([(SeedIds.DesignReview.DecisionD4, "open"), (SeedIds.DesignReview.DecisionD5, "open"), (SeedIds.DesignReview.QuestionQ2, "open")]);
        (comment.Attachment, comment.Selector, comment.Name, comment.Quote, comment.Parent).ShouldBe((SeedIds.DesignReview.Page, "#opt-card", "Option A card", "A card on Recordings", null));
    }

    [Test]
    public void Seed_WhenRead_ShouldHaveTheThreeFormsThePageNames()
    {
        var html = SeedAttachmentBlobs.Contents[SeedAttachmentBlobs.ReviewDesignKey];

        foreach (var form in new[] { SeedIds.DesignReview.DecisionD4, SeedIds.DesignReview.DecisionD5, SeedIds.DesignReview.QuestionQ2 })
        {
            html.ShouldContain($"data-lavish-question=\"{form}\"");
        }

        html.ShouldContain("value=\"recommended\"");
        html.ShouldContain("value=\"alternative:1\"");
        html.ShouldNotContain("base64");
        Encoding.UTF8.GetByteCount(html).ShouldBeLessThan(20_000);
    }

    [Test]
    public async Task Migration_WhenApplied_ShouldAllowTheDesignTokenKindsAndTheDesignSessionMode()
    {
        await using var connection = await OpenDatabaseAsync();

        var kinds = await connection.QuerySingleAsync<string>("SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'transfer_token_kind_check'");
        var modes = await connection.QuerySingleAsync<string>("SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'agent_session_mode_check'");

        kinds.ShouldContain("'designFrame'");
        kinds.ShouldContain("'designUpload'");
        modes.ShouldContain("'design'");
    }
}
