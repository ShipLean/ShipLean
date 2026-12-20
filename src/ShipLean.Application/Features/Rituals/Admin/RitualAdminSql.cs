namespace ShipLean.Application.Features.Rituals.Admin;

// The statements of the admin service. Every time they write is a value read from the database clock, never a node's.
internal static class RitualAdminSql
{
    public const string Clock = "SELECT clock_timestamp()";

    // The connections a project may use: the instance's live ones.
    public const string Connections = "SELECT id AS Id, name AS Name FROM agent_connection WHERE archived_at IS NULL ORDER BY lower(name) COLLATE \"C\", id";

    public const string DefaultConnectionName = """
        SELECT c.name FROM project p JOIN agent_connection c ON c.id = p.agent_connection_id AND c.archived_at IS NULL WHERE p.id = @projectId
        """;

    public const string ConnectionIsLive = "SELECT EXISTS (SELECT 1 FROM agent_connection WHERE id = @connectionId AND archived_at IS NULL)";

    // The ritual's own connection is sent only while it is live: an archived one reads as the project's connection, which is what the next save stores.
    public const string FormRitual = """
        SELECT r.id AS Id, r.name AS Name, r.prompt AS Prompt, r.cron AS Cron, c.id AS ConnectionId, r.enabled AS Enabled
        FROM ritual r
        LEFT JOIN agent_connection c ON c.id = r.connection_id AND c.archived_at IS NULL
        WHERE r.id = @ritualId AND r.project_id = @projectId
        """;

    public const string Insert = """
        INSERT INTO ritual (id, project_id, name, prompt, cron, connection_id, enabled, next_due_at, saved_by, saved_at, created_at)
        VALUES (@id, @projectId, @name, @prompt, @cron, @connectionId, @enabled, @nextDueAt, @userId, @now, @now)
        """;

    // Reads the ritual's row and holds its lock until the transaction ends. The scheduler moves next_due_at in a transaction of its own under
    // the same lock, so what this returns is the row after any run that was claimed first. The clock is not read here: Postgres may work out
    // a select list before it waits for a lock, so a clock in this statement could be older than the lock. Clock is read as a statement of its
    // own once the lock is held.
    public const string Lock = """
        SELECT cron AS Cron, enabled AS Enabled, next_due_at AS NextDueAt
        FROM ritual WHERE id = @ritualId AND project_id = @projectId FOR UPDATE
        """;

    public const string Update = """
        UPDATE ritual SET name = @name, prompt = @prompt, cron = @cron, connection_id = @connectionId, enabled = @enabled, next_due_at = @nextDueAt,
                          saved_by = @userId, saved_at = @now
        WHERE id = @ritualId
        """;

    // The switch is not a save: saved_by and saved_at stay.
    public const string Switch = "UPDATE ritual SET enabled = @enabled, next_due_at = @nextDueAt WHERE id = @ritualId";
}
