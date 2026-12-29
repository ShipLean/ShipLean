using System.Diagnostics;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport.Builders;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Estimates;

[TestFixture]
public class TokenEstimatesTests : TokenEstimatesContract
{
    private PostgresWorkItemStoreArrangement _arrangement = null!;
    private NpgsqlDataSource _dataSource = null!;
    private TokenEstimates _estimates = null!;

    protected override ITokenEstimates Estimates => _estimates;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _arrangement = await PostgresWorkItemStoreArrangement.CreateAsync();
        _dataSource = NpgsqlDataSource.Create(Application.Database.DatabaseServices.PinUtc(_arrangement.Database.ConnectionString));
        _estimates = new TokenEstimates(_dataSource);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _arrangement.DisposeAsync();
    }

    protected override async Task<Guid> ArrangeProjectAsync(bool tokens = true)
    {
        var project = await _arrangement.ArrangeProjectAsync();
        if (tokens)
        {
            await using var connection = await _arrangement.Database.OpenAsync();
            await ProjectEstimates.UseTokensAsync(connection, project.ProjectId);
        }

        return project.ProjectId;
    }

    protected override async Task<Guid> AddAsync(
        Guid projectId, WorkItemTypeId type, Guid? parentId = null, long? estimate = null, StateCategory state = StateCategory.Proposed)
    {
        var name = type.ToString().ToLowerInvariant();
        await using var connection = await _arrangement.Database.OpenAsync();
        if (type is WorkItemTypeId.Bau or WorkItemTypeId.Meeting)
        {
            // The schema keeps these alone today. The function still leaves them out, so this database lets one have a parent.
            await connection.ExecuteAsync(
                """
                ALTER TABLE work_item DROP CONSTRAINT IF EXISTS ck_work_item_bau_alone, DROP CONSTRAINT IF EXISTS ck_work_item_meeting_alone,
                                      DROP CONSTRAINT IF EXISTS ck_work_item_parent_type_allowed
                """);
        }

        var builder = new WorkItemBuilder(projectId).WithType(name);
        if (parentId is { } parent)
        {
            builder.WithParent(parent);
        }

        var id = await builder.InsertAsync(connection);
        // The arranged project has no Resolved states.
        await connection.ExecuteAsync(
            """
            INSERT INTO state (id, project_id, type, name, category, sort_order)
            SELECT gen_random_uuid(), @projectId, @name, 'Resolved', 'resolved', 9
            WHERE @category = 'resolved' AND NOT EXISTS (SELECT 1 FROM state WHERE project_id = @projectId AND type = @name AND category = 'resolved')
            """,
            new { projectId, name, category = Category(state) });
        await connection.ExecuteAsync(
            """
            UPDATE work_item w SET estimate_tokens = @estimate,
                state_id = (SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = w.type AND s.category = @category ORDER BY s.sort_order LIMIT 1)
            WHERE w.id = @id
            """,
            new { id, estimate, category = Category(state) });
        return id;
    }

    protected override async Task MoveUnderAsync(Guid itemId, Guid parentId)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync(
            "UPDATE work_item SET parent_id = @parentId, parent_type = (SELECT type FROM work_item WHERE id = @parentId) WHERE id = @itemId",
            new { itemId, parentId });
    }

    [Test]
    public async Task For_WhenProjectHas3000Items_ShouldAskOnce()
    {
        var project = await ArrangeProjectAsync();
        var roots = new List<Guid>();
        for (var i = 0; i < 200; i++)
        {
            roots.Add(Guid.NewGuid());
        }

        await using (var connection = await _arrangement.Database.OpenAsync())
        {
            // 200 stories, each over 14 tasks of 1k.
            await connection.ExecuteAsync(
                """
                INSERT INTO work_item (id, project_id, number, key, type, title, state_id, backlog_order, parent_id, parent_type, estimate_tokens, created_at)
                SELECT coalesce(i.id, gen_random_uuid()), @project, i.number, 'BIG-' || i.number, i.type, 'Item',
                       (SELECT s.id FROM state s WHERE s.project_id = @project AND s.type = i.type ORDER BY s.sort_order LIMIT 1),
                       lpad(i.number::text, 8, '0'), i.parent, CASE WHEN i.parent IS NOT NULL THEN 'story' END, i.estimate, now()
                FROM (
                    SELECT r.id, r.n::int AS number, 'story' AS type, NULL::uuid AS parent, NULL::bigint AS estimate
                    FROM unnest(@roots) WITH ORDINALITY r(id, n)
                    UNION ALL
                    SELECT NULL, (200 + (r.n - 1) * 14 + t)::int, 'task', r.id, 1000
                    FROM unnest(@roots) WITH ORDINALITY r(id, n) CROSS JOIN generate_series(1, 14) t
                ) i
                """,
                new { project, roots = roots.ToArray() });
        }

        using var test = new Activity("token-estimates-test").Start();
        var commands = 0;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Npgsql",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == test.TraceId && activity.Tags.Any(t => t.Key is "db.statement" or "db.query.text"))
                {
                    Interlocked.Increment(ref commands);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        var estimates = (await _estimates.ForAsync(project, roots))!;

        commands.ShouldBe(1);
        estimates.Count.ShouldBe(200);
        estimates.Values.ShouldAllBe(e => e == new TokenEstimateDto(null, 14_000, 14_000, 0, false));
    }

    private static string Category(StateCategory state) => state switch
    {
        StateCategory.Proposed => "proposed",
        StateCategory.InProgress => "inProgress",
        StateCategory.Resolved => "resolved",
        StateCategory.Completed => "completed",
        StateCategory.Removed => "removed",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
