using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Turns Rituals on or off for a project by writing project.rituals_enabled, the flag ProjectSummaryDto.RitualsEnabled reads.
// Only SHIP has it on in the seed; any other project a test uses needs this first.
public static class ProjectRituals
{
    public static async Task SetEnabledAsync(NpgsqlConnection connection, Guid projectId, bool enabled = true)
    {
        var updated = await connection.ExecuteAsync("UPDATE project SET rituals_enabled = @enabled WHERE id = @projectId", new { projectId, enabled });
        if (updated != 1)
        {
            throw new InvalidOperationException($"No project {projectId} to turn Rituals {(enabled ? "on" : "off")} for.");
        }
    }
}
