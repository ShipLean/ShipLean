using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Turns Meetings on or off for a project by writing project.meetings_enabled, the flag ProjectSummaryDto.MeetingsEnabled reads.
// Only SHIP has it on in the seed; any other project a test uses needs this first.
public static class ProjectMeetings
{
    public static async Task SetEnabledAsync(NpgsqlConnection connection, Guid projectId, bool enabled = true)
    {
        var updated = await connection.ExecuteAsync("UPDATE project SET meetings_enabled = @enabled WHERE id = @projectId", new { projectId, enabled });
        if (updated != 1)
        {
            throw new InvalidOperationException($"No project {projectId} to turn Meetings {(enabled ? "on" : "off")} for.");
        }
    }
}
