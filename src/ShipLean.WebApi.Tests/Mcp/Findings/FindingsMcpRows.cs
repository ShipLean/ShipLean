using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.Findings;

// PART is the seeded project Joel is not in: naming it answers like an unknown project.
public sealed class FindingsMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("findings_guide", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
        new("findings_report", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
    ];
}
