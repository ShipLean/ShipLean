using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// PART is the seeded project Joel is not in; a key no member can see answers as one that does not exist.
public sealed class DesignMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("mark_attachment", McpScopes.Write, ProjectRole.Member, """{"item":"PART-1","names":["sweep.png"],"screen_mockup":true}"""),
        new("design_mockups", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
        new("design_review", McpScopes.Read, ProjectRole.Member, """{"feature":"PART-1","name":"review.html"}""", ReadOnly: true),
        new("design_system", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
    ];
}
