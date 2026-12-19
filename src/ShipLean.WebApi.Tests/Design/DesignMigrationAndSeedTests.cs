using System.Text;
using Dapper;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Design;

// db/migrations/202612171200_design_mockups.sql and db/seed/0016_ship_design.sql: SHIP has Design on, and SHIP-104 has the four seeded files.
[TestFixture]
public class DesignMigrationAndSeedTests : ApiFixture
{
    private sealed record SeededFile(Guid Id, string Name, string ContentType, long SizeBytes, string StorageRef, bool ScreenMockup);

    [Test]
    public async Task MigrationAndSeed_WhenApplied_ShouldMarkThreeFilesOnShip104()
    {
        await using var connection = await OpenDatabaseAsync();

        var files = (await connection.QueryAsync<SeededFile>(
            """
            SELECT id AS Id, name AS Name, content_type AS ContentType, size_bytes AS SizeBytes, storage_ref AS StorageRef, screen_mockup AS ScreenMockup
            FROM attachment
            WHERE work_item_id = @feature AND archived_at IS NULL AND NOT design
            ORDER BY id
            """,
            new { feature = SeedIds.Design.Feature })).ToList();
        var designOn = await connection.QueryAsync<(string Key, bool DesignEnabled)>("SELECT key, design_enabled FROM project ORDER BY key");

        designOn.Where(p => p.DesignEnabled).Select(p => p.Key).ShouldBe(["SHIP"]);
        files.Select(f => (f.Id, f.Name, f.ContentType, f.ScreenMockup)).ShouldBe(
        [
            (SeedIds.Design.Page, "dashboard.html", "text/html", true),
            (SeedIds.Design.ScreenLight, "dashboard-light.png", "image/png", true),
            (SeedIds.Design.ScreenDark, "dashboard-dark.png", "image/png", true),
            (SeedIds.Design.PageStyles, "dashboard.css", "text/css", false),
        ]);
        files.Count(f => f.ScreenMockup).ShouldBe(3);
        files.Select(f => f.SizeBytes).ShouldBe(files.Select(f => BlobLength(f.StorageRef)));
    }

    [Test]
    public async Task Migration_WhenApplied_ShouldAllowTheMockupFrameTokenKind()
    {
        await using var connection = await OpenDatabaseAsync();

        var definition = await connection.QuerySingleAsync<string>("SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'transfer_token_kind_check'");

        definition.ShouldContain("'mockupFrame'");
    }

    private static long BlobLength(string storageRef)
        => SeedAttachmentBlobs.Contents.TryGetValue(storageRef, out var text) ? Encoding.UTF8.GetByteCount(text) : SeedAttachmentBlobs.PictureLength(storageRef);
}
