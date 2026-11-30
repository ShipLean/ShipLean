using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Schema;

[TestFixture]
public class SchemaMeetingTypeTests
{
    private const string Script = "202611301000_meetings_meeting_type.sql";

    private static readonly string[] SeededProjectKeys = ["SHIP", "PAY", "MOB", "DATA", "OPS", "PART", "ARCH", "EMPT"];

    private FreshDatabase _database = null!;

    [OneTimeSetUp]
    public async Task SetUp() => _database = await FreshDatabase.CreateAsync();

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task Meeting_WhenInserted_ShouldHaveNoParentOrSprint()
    {
        await using var connection = await _database.OpenAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);

        await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("meeting").InsertAsync(connection);

        var withParent = await Should.ThrowAsync<PostgresException>(async () => await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("meeting").WithParent(feature).InsertAsync(connection));
        withParent.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        var withSprint = await Should.ThrowAsync<PostgresException>(async () => await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("meeting").WithSprint(SeedIds.Sprints.Sprint24).InsertAsync(connection));
        withSprint.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        withSprint.ConstraintName.ShouldBe("ck_work_item_meeting_alone");
    }

    [Test]
    public async Task Task_WhenParentIsMeeting_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();
        var meeting = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("meeting").InsertAsync(connection);

        var ex = await Should.ThrowAsync<PostgresException>(async () => await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").WithParent(meeting).InsertAsync(connection));

        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task Meeting_WhenProjectHasNoMeetingState_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();
        var projectId = Guid.NewGuid();
        await connection.ExecuteAsync("INSERT INTO project (id, key, name) VALUES (@projectId, 'NOMS', 'No meeting state')", new { projectId });
        await connection.ExecuteAsync(
            "INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (gen_random_uuid(), @projectId, 'story', 'New', 'proposed', 1)", new { projectId });

        var ex = await Should.ThrowAsync<PostgresException>(async () => await new WorkItemBuilder(projectId).WithType("meeting").InsertAsync(connection));

        ex.SqlState.ShouldBe(PostgresErrorCodes.NotNullViolation);
    }

    [Test]
    public async Task Meeting_WhenSeeded_ShouldHaveOneRecordedStateInEveryProject()
    {
        await using var connection = await _database.OpenAsync();

        var states = (await connection.QueryAsync<(string Name, string Category, int SortOrder, int Count)>(
            """
            SELECT s.name, s.category, s.sort_order, count(*)::int
            FROM state s JOIN project p ON p.id = s.project_id
            WHERE s.type = 'meeting' AND s.archived_at IS NULL AND p.key = ANY(@seeded)
            GROUP BY s.name, s.category, s.sort_order
            """, new { seeded = SeededProjectKeys })).ToList();

        states.ShouldBe([("Recorded", "completed", 1, SeededProjectKeys.Length)]);
    }

    [Test]
    public async Task Migration_ShouldGiveEveryProjectOneRecordedState()
    {
        await using var connection = await _database.OpenAsync();
        var projectId = Guid.NewGuid();
        await connection.ExecuteAsync("INSERT INTO project (id, key, name) VALUES (@projectId, 'MIGM', 'Migrated')", new { projectId });
        await connection.ExecuteAsync(
            "INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (gen_random_uuid(), @projectId, 'story', 'New', 'proposed', 1)", new { projectId });
        await connection.ExecuteAsync("INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (gen_random_uuid(), @projectId, 'epic', 'New', 'proposed', 1)", new { projectId });
        // The migration's statements that a second run can repeat: the constraints, the table and the column are already there.
        var inserts = ReadScript().Split("INSERT INTO state", 2)[1].Split("ALTER TABLE project", 2)[0];

        await connection.ExecuteAsync("INSERT INTO state" + inserts);

        var states = (await connection.QueryAsync<(string Name, string Category, int SortOrder)>(
            "SELECT name, category, sort_order FROM state WHERE project_id = @projectId AND type = 'meeting'", new { projectId })).ToList();
        states.ShouldBe([("Recorded", "completed", 1)]);
    }

    [Test]
    public async Task MeetingsEnabled_WhenProjectCreated_ShouldDefaultToFalse()
    {
        await using var connection = await _database.OpenAsync();
        var projectId = Guid.NewGuid();

        await connection.ExecuteAsync("INSERT INTO project (id, key, name) VALUES (@projectId, 'DFLT', 'Default flag')", new { projectId });

        (await connection.QuerySingleAsync<bool>("SELECT meetings_enabled FROM project WHERE id = @projectId", new { projectId })).ShouldBeFalse();
    }

    [Test]
    public async Task MeetingsEnabled_WhenSeeded_ShouldBeTrueOnShipOnly()
    {
        await using var connection = await _database.OpenAsync();

        var enabled = (await connection.QueryAsync<Guid>("SELECT id FROM project WHERE meetings_enabled")).ToList();

        enabled.ShouldBe([SeedIds.Projects.Ship]);
    }

    [Test]
    public async Task Meeting_WhenSeeded_ShouldHaveTwoAttendeesAndOneLink()
    {
        await using var connection = await _database.OpenAsync();

        var attendees = (await connection.QueryAsync<(string Name, Guid? UserId)>(
            "SELECT name_text, user_id FROM meeting_attendee WHERE work_item_id = @id ORDER BY sort_order", new { id = SeedIds.WorkItems.ShipMeeting })).ToList();
        var links = (await connection.QueryAsync<(Guid Target, string Type)>(
            "SELECT target_id, link_type FROM work_item_link WHERE source_id = @id AND archived_at IS NULL", new { id = SeedIds.WorkItems.ShipMeeting })).ToList();
        var item = await connection.QuerySingleAsync<(string Key, string Type, string Title)>("SELECT key, type, title FROM work_item WHERE id = @id", new { id = SeedIds.WorkItems.ShipMeeting });

        attendees.ShouldBe([("Joel", SeedIds.Users.Joel), ("Matt (Contoso)", null)]);
        links.ShouldBe([(SeedIds.WorkItems.Ship101, "related")]);
        item.ShouldBe(("SHIP-88", "meeting", "Sprint planning"));
    }

    [Test]
    public async Task MeetingAttendee_WhenUserIsUnknown_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();

        var ex = await Should.ThrowAsync<PostgresException>(async () => await connection.ExecuteAsync(
            "INSERT INTO meeting_attendee (id, work_item_id, sort_order, name_text, user_id) VALUES (gen_random_uuid(), @id, 9, 'Ghost', gen_random_uuid())", new { id = SeedIds.WorkItems.ShipMeeting }));

        ex.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Test]
    public async Task MeetingAttendee_WhenPositionIsTaken_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();

        var ex = await Should.ThrowAsync<PostgresException>(async () => await connection.ExecuteAsync(
            "INSERT INTO meeting_attendee (id, work_item_id, sort_order, name_text) VALUES (gen_random_uuid(), @id, 1, 'Twin')", new { id = SeedIds.WorkItems.ShipMeeting }));

        ex.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task Meeting_WhenDurationIsNotPositive_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("meeting").InsertAsync(connection);

        var ex = await Should.ThrowAsync<PostgresException>(async () => await connection.ExecuteAsync(
            "INSERT INTO meeting (work_item_id, started_at, duration_minutes) VALUES (@id, now(), 0)", new { id }));

        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    private static string ReadScript()
    {
        var assembly = typeof(DatabaseScripts).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith(Script, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
