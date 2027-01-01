using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.FeatureDemos;

// PART is the seeded project Joel is not in. No PART item is seeded: a key in a project the caller is not in answers exactly like an unknown one.
public sealed class FeatureDemoMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("create_feature_demo", McpScopes.Write, ProjectRole.Member, """{"feature":"PART-1"}"""),
        new("list_feature_demos", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
    ];
}
