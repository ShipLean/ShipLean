using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.AgentSession;

public sealed class AgentSessionMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("attach_run_log", McpScopes.Write, ProjectRole.Member, """{"log":"text"}""", NoProject: "Names no item: it stores the run log of the caller's own session, and only a session token may call it."),
    ];
}
