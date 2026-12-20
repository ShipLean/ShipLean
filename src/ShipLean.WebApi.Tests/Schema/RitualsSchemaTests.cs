using Dapper;
using Npgsql;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Schema;

// The rituals tables: a ritual's session has a ritual and no work item, and the database refuses a second live session, a repeated occurrence and a run whose outcome and reason disagree.
[TestFixture]
public class RitualsSchemaTests
{
    private static readonly DateTimeOffset Occurrence = new(TimeProvider.System.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);

    private FreshDatabase _database = null!;
    private Guid _connection;

    [OneTimeSetUp]
    public async Task SetUp()
    {
        _database = await FreshDatabase.CreateAsync();
        await using var connection = await _database.OpenAsync();
        _connection = await AgentSessionSeeds.InsertConnectionAsync(connection);
    }

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    private static async Task<Guid> InsertRitualAsync(NpgsqlConnection connection)
    {
        var id = Guid.CreateVersion7();
        await connection.ExecuteAsync(
            """
            INSERT INTO ritual (id, project_id, name, prompt, cron, enabled, next_due_at, saved_by, saved_at, created_at)
            VALUES (@id, @project, 'Nightly check', 'Check the dependencies.', '0 2 * * *', true, now() + interval '1 day', @user, now(), now())
            """,
            new { id, project = SeedIds.Projects.Ship, user = SeedIds.Users.Joel });
        return id;
    }

    private async Task<Guid> InsertSessionAsync(NpgsqlConnection connection, string mode, Guid? ritualId, Guid? workItemId, string state = "completed")
    {
        var id = Guid.CreateVersion7();
        await connection.ExecuteAsync(
            """
            INSERT INTO agent_session (id, work_item_id, ritual_id, mode, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at)
            VALUES (@id, @workItemId, @ritualId, @mode, @connection, @state, 'https://github.com/ShipLean/ShipLean.git', 'main', now(), @user, now())
            """,
            new { id, workItemId, ritualId, mode, state, connection = _connection, user = SeedIds.Users.Joel });
        return id;
    }

    private static async Task InsertRunAsync(NpgsqlConnection connection, Guid ritualId, string outcome, string? reason, DateTimeOffset? scheduledFor = null, Guid? sessionId = null)
    {
        var scheduled = scheduledFor ?? Occurrence;
        await connection.ExecuteAsync(
            """
            INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, acts_as, created_at, claimed_by_host, outcome, reason, missed_count, late_limit_minutes, agent_session_id)
            VALUES (@id, @ritualId, 'schedule', @scheduled, @user, now(), 'node-a', @outcome, @reason,
                    CASE WHEN @reason = 'missed' THEN 1 END, CASE WHEN @reason = 'missed' THEN 360 END, @sessionId)
            """,
            new { id = Guid.CreateVersion7(), ritualId, scheduled, user = SeedIds.Users.Joel, outcome, reason, sessionId });
    }

    private static async Task<PostgresException> RefusedAsync(Func<Task> write) => await Should.ThrowAsync<PostgresException>(write);

    [Test]
    public async Task AgentSession_WhenRitualSessionHasAWorkItem_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").InsertAsync(connection);

        var refused = await RefusedAsync(() => InsertSessionAsync(connection, "ritual", ritual, item));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task AgentSession_WhenWorkItemSessionHasNoWorkItem_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();

        var refused = await RefusedAsync(() => InsertSessionAsync(connection, "implement", null, null));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task AgentSession_WhenRitualSessionHasNoRitual_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();

        var refused = await RefusedAsync(() => InsertSessionAsync(connection, "ritual", null, null));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task AgentSession_WhenRitualSessionHasARitualAndNoWorkItem_ShouldBeAccepted()
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);

        var session = await InsertSessionAsync(connection, "ritual", ritual, null);

        (await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session WHERE id = @session AND work_item_id IS NULL", new { session })).ShouldBe(1);
    }

    [Test]
    public async Task AgentSession_WhenRitualHasASecondLiveSession_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);
        await InsertSessionAsync(connection, "ritual", ritual, null, "working");

        var refused = await RefusedAsync(() => InsertSessionAsync(connection, "ritual", ritual, null, "inputRequired"));

        refused.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task AgentSession_WhenRitualHasAnEndedSessionAndALiveOne_ShouldBeAccepted()
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);
        await InsertSessionAsync(connection, "ritual", ritual, null, "completed");

        var live = await InsertSessionAsync(connection, "ritual", ritual, null, "submitted");

        (await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session WHERE ritual_id = @ritual", new { ritual })).ShouldBe(2);
        live.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task RitualRun_WhenTheSameOccurrenceTwice_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);
        await InsertRunAsync(connection, ritual, "blocked", "noConnection");

        var refused = await RefusedAsync(() => InsertRunAsync(connection, ritual, "blocked", "noConnection"));

        refused.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [TestCase("skipped", "noConnection")]
    [TestCase("skipped", "ritualsOff")]
    [TestCase("skipped", null)]
    [TestCase("blocked", "missed")]
    [TestCase("blocked", "stillRunning")]
    [TestCase("blocked", null)]
    [TestCase("started", "missed")]
    public async Task RitualRun_WhenOutcomeAndReasonDisagree_ShouldBeRejected(string outcome, string? reason)
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);

        var refused = await RefusedAsync(() => InsertRunAsync(connection, ritual, outcome, reason));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [TestCase("skipped", "stillRunning")]
    [TestCase("skipped", "waitingForAnswer")]
    [TestCase("skipped", "missed")]
    [TestCase("blocked", "noRepository")]
    [TestCase("blocked", "actorLeft")]
    public async Task RitualRun_WhenOutcomeAndReasonAgree_ShouldBeAccepted(string outcome, string reason)
    {
        await using var connection = await _database.OpenAsync();
        var ritual = await InsertRitualAsync(connection);

        await InsertRunAsync(connection, ritual, outcome, reason);

        (await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM ritual_run WHERE ritual_id = @ritual AND reason = @reason", new { ritual, reason })).ShouldBe(1);
    }

    [Test]
    public async Task Ritual_WhenEnabledWithoutANextDueTime_ShouldBeRejected()
    {
        await using var connection = await _database.OpenAsync();

        var refused = await RefusedAsync(() => connection.ExecuteAsync(
            """
            INSERT INTO ritual (id, project_id, name, prompt, cron, enabled, next_due_at, saved_by, saved_at, created_at)
            VALUES (@id, @project, 'No time', 'Do it.', '0 2 * * *', true, NULL, @user, now(), now())
            """,
            new { id = Guid.CreateVersion7(), project = SeedIds.Projects.Ship, user = SeedIds.Users.Joel }));

        refused.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }
}
