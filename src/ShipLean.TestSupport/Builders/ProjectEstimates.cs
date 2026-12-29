using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Switches a project to token estimates by writing project.estimate_unit. Every seeded project estimates in story points,
// so a test of token behaviour needs this first.
public static class ProjectEstimates
{
    public static async Task UseTokensAsync(NpgsqlConnection connection, Guid projectId)
    {
        var updated = await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'tokens' WHERE id = @projectId", new { projectId });
        if (updated != 1)
        {
            throw new InvalidOperationException($"No project {projectId} to switch to token estimates.");
        }
    }
}
