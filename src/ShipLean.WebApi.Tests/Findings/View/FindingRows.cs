using Dapper;
using Npgsql;

namespace ShipLean.WebApi.Tests.Findings.View;

// Writes Findings rows straight into the tables, with the name and installation rows the collector keeps beside them. A
// person is a number here: the bytes the reader counts are that number's.
internal sealed class FindingRows(NpgsqlConnection connection, Guid projectId)
{
    // Count events of one name at one time. With People they are shared out among persons FirstPerson onwards.
    public async Task AddAsync(
        string name, DateTimeOffset at, int count = 1, string source = "web", string installation = "app.example.com",
        int people = 0, int firstPerson = 1, string? agent = null)
    {
        await connection.ExecuteAsync(
            """
            INSERT INTO finding (project_id, at, received_at, source, installation, name, person, agent, library)
            SELECT @projectId, @at, @at, @source, @installation, @name,
                   CASE WHEN @people > 0 THEN int4send(@firstPerson + (n % NULLIF(@people, 0))) END, @agent, 'test'
            FROM generate_series(0, @count - 1) AS n
            """,
            new { projectId, at, source, installation, name, people, firstPerson, agent, count });
        await connection.ExecuteAsync(
            "INSERT INTO finding_name (project_id, source, name, first_at) VALUES (@projectId, @source, @name, @at) ON CONFLICT DO NOTHING",
            new { projectId, source, name, at });
        await AddInstallationAsync(installation, at);
    }

    // The first row inserted wins: a later one for the same installation keeps its first_at.
    public Task AddInstallationAsync(string installation, DateTimeOffset firstAt) => connection.ExecuteAsync(
        "INSERT INTO finding_installation (project_id, installation, first_at) VALUES (@projectId, @installation, @firstAt) ON CONFLICT DO NOTHING",
        new { projectId, installation, firstAt });
}
