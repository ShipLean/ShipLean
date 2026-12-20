using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.DemoAssets;

// PART is the seeded project Joel is not in; a key no member can see answers as one that does not exist.
public sealed class DemoAssetMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("demo_assets", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
        new("save_demo_asset", McpScopes.Write, ProjectRole.Admin, """{"project":"PART","name":"Sweep","kind":"music","file_name":"sweep.mp3"}"""),
    ];
}
