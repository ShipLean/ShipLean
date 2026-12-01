using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.Meetings;

// PART is the seeded project Joel is not in; a meeting key in it answers as one that does not exist.
public sealed class EditMeetingsMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("list_meetings", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
        new("update_meeting", McpScopes.Write, ProjectRole.Member, """{"key":"PART-1","title":"Sweep"}"""),
    ];
}
