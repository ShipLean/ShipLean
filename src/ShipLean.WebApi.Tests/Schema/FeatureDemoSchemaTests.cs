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

        rows.ShouldBe(
            [.. ids.Select((id, at) => (id, true, at == 1, at == 5))], ignoreOrder: true);
    }
}
