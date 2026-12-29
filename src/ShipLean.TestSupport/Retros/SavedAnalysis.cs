using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Retros;

// Inserts a saved retro analysis of one sprint, for a test that needs the sprint to have one and reads nothing in it. A test that
// closes the sprint itself passes a time after the close.
public static class SavedAnalysis
{
    private const string Insert =
        """
        INSERT INTO retro_analysis (id, project_id, scope_kind, sprint_id, created_by_user_id, agent_name, embedding_model, report_markdown, created_at)
        VALUES (@id, @projectId, 'sprint', @sprintId, @userId, 'Test agent', 'test-model', 'Test analysis.', @createdAt)
        """;

    public static async Task InsertAsync(NpgsqlConnection connection, Guid projectId, Guid sprintId, Guid userId, DateTimeOffset createdAt)
        => await connection.ExecuteAsync(Insert, new { id = Guid.NewGuid(), projectId, sprintId, userId, createdAt });

    // For a test that holds only the database's connection string.
    public static async Task InsertAsync(string connectionString, Guid projectId, Guid sprintId, Guid userId, DateTimeOffset createdAt)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await InsertAsync(connection, projectId, sprintId, userId, createdAt);
    }
}
