using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Meetings.Record;

// PART is not Joel's project, so both calls answer as an unknown project or key does.
public sealed class MeetingRecordMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("add_meeting", McpScopes.Write, ProjectRole.Member, """{"project":"PART","title":"Sweep","started_at":"2026-10-19T09:10:00Z"}"""),
        new("get_meeting", McpScopes.Read, ProjectRole.Member, """{"key":"PART-1"}""", ReadOnly: true),
    ];
}
