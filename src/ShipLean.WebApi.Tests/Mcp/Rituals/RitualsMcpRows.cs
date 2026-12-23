using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.Rituals;

// PART is the seeded project Joel is not in; a key no member can see answers as one that does not exist.
public sealed class RitualsMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("create_ritual", McpScopes.Plan, ProjectRole.Admin, """{"project":"PART","name":"Sweep","prompt":"Check.","schedule":{"kind":"every_day","time":"02:00"}}""", ReadOnly: true),
    ];
}
