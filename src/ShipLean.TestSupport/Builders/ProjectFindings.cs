using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Turns Findings on or off for a project by writing project.findings_enabled and its app name. No seed project has it on.
public static class ProjectFindings
{
    public static async Task SetEnabledAsync(NpgsqlConnection connection, Guid projectId, string appName, bool enabled = true)
    {
        var updated = await connection.ExecuteAsync(
            "UPDATE project SET findings_enabled = @enabled, findings_app_name = @appName WHERE id = @projectId", new { projectId, appName, enabled });
        if (updated != 1)
        {
            throw new InvalidOperationException($"No project {projectId} to turn Findings {(enabled ? "on" : "off")} for.");
        }
    }
}
