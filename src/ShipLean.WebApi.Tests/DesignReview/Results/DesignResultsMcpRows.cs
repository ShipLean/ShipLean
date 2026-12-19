using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// PART is the seeded project Joel is not in; a key no member can see answers as one that does not exist.
public sealed class DesignResultsMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("reply_to_design", McpScopes.Write, ProjectRole.Member,
            """{"feature":"PART-1","name":"review.html","replies":[{"comment":"5b0a0002-0000-4000-8000-000000000001","changed":false,"reply":"Kept."}]}"""),
    ];
}
