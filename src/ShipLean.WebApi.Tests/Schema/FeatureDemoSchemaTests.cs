using Dapper;
using Npgsql;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Demos;

namespace ShipLean.WebApi.Tests.Schema;

// The feature_demo table's own rules, and that every row helper writes rows it accepts.
[TestFixture]
public class FeatureDemoSchemaTests
{
    private FreshDatabase _database = null!;

    [OneTimeSetUp]
    public async Task SetUp() => _database = await FreshDatabase.CreateAsync();

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task FeatureDemoTable_WhenViaIsClose_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();
        var feature = await FeatureDemoRows.FinishedFeatureAsync(connection, SeedIds.Projects.Ship);

        var refused = await Should.ThrowAsync<PostgresException>(async () => await FeatureDemoRows.RequestedAsync(connection, feature, via: "close"));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task FeatureDemoRows_WhenEachStateIsArranged_ShouldBeAccepted()
    {
        await using var connection = await _database.OpenAsync();

        async Task<Guid> ArrangeAsync(Func<FeatureDemoArranged, Task<FeatureDemoArranged>> state)
            => (await state(await FeatureDemoRows.FinishedFeatureAsync(connection, SeedIds.Projects.Ship))).FeatureId;

        Guid[] ids =
        [
            await ArrangeAsync(f => FeatureDemoRows.RequestedAsync(connection, f, via: "mcp")),
            await ArrangeAsync(f => FeatureDemoRows.WaitingAsync(connection, f, "Waiting.")),
            await ArrangeAsync(f => FeatureDemoRows.BlockedAsync(connection, f, "Blocked.")),
            await ArrangeAsync(f => FeatureDemoRows.WorkingAsync(connection, f)),
            await ArrangeAsync(f => FeatureDemoRows.FailedAsync(connection, f)),
            await ArrangeAsync(async f =>
            {
                var ready = await FeatureDemoRows.ReadyAsync(connection, f);
                await FeatureDemoRows.ReplacedVideoAsync(connection, ready, "replaced-1");
                return ready;
            }),
        ];

        var rows = await connection.QueryAsync<(Guid Id, bool Item, bool Waits, bool Video)>(
            "SELECT feature_id, work_item_id IS NOT NULL, waits_for_analysis, video_attachment_id IS NOT NULL FROM feature_demo WHERE feature_id = ANY(@ids)", new { ids });

        // Waiting (1) and blocked (2) have no hidden item yet; only the last has a video.
        rows.ShouldBe(
            [.. ids.Select((id, at) => (id, at is not (1 or 2), at == 1, at == 5))], ignoreOrder: true);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FeatureDemoRows_WhenAskedAgainAfterAVideo_ShouldKeepTheHiddenItem(bool waiting)
    {
        await using var connection = await _database.OpenAsync();
        var ready = await FeatureDemoRows.ReadyAsync(connection, await FeatureDemoRows.FinishedFeatureAsync(connection, SeedIds.Projects.Ship));

        var again = waiting
            ? await FeatureDemoRows.WaitingAsync(connection, ready, "Waiting.")
            : await FeatureDemoRows.BlockedAsync(connection, ready, "Blocked.");

        var item = await connection.QuerySingleAsync<Guid?>("SELECT work_item_id FROM feature_demo WHERE feature_id = @id", new { id = again.FeatureId });
        item.ShouldBe(ready.ItemId);
    }

    [Test]
    public async Task FeatureDemoRows_WhenARemakeFails_ShouldAskAfterTheDeliveredVideo()
    {
        await using var connection = await _database.OpenAsync();
        var ready = await FeatureDemoRows.ReadyAsync(connection, await FeatureDemoRows.FinishedFeatureAsync(connection, SeedIds.Projects.Ship));

        var failed = await FeatureDemoRows.FailedAsync(connection, ready);

        var times = await connection.QuerySingleAsync<(DateTime Delivered, DateTime Requested, DateTime Ended)>(
            """
            SELECT d.delivered_at, d.requested_at, s.ended_at FROM feature_demo d JOIN agent_session s ON s.work_item_id = d.work_item_id
            WHERE d.feature_id = @id
            """,
            new { id = failed.FeatureId });
        times.Requested.ShouldBeGreaterThan(times.Delivered);
        times.Ended.ShouldBeGreaterThanOrEqualTo(times.Requested);
    }
}
