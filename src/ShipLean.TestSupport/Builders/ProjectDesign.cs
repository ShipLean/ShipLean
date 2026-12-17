using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Turns Design on or off for a project by writing project.design_enabled, the flag ProjectSummaryDto.DesignEnabled reads.
// Only SHIP has it on in the seed; any other project a test uses needs this first.
public static class ProjectDesign
{
    public static async Task SetEnabledAsync(NpgsqlConnection connection, Guid projectId, bool enabled = true)
    {
        var updated = await connection.ExecuteAsync("UPDATE project SET design_enabled = @enabled WHERE id = @projectId", new { projectId, enabled });
        if (updated != 1)
        {
            throw new InvalidOperationException($"No project {projectId} to turn Design {(enabled ? "on" : "off")} for.");
        }
    }
}
