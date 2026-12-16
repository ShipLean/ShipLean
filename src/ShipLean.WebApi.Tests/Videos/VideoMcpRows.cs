using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Videos;

// PART is the seeded project Joel is not in. publish_video is called without a plan, so it only previews.
public sealed class VideoMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("publish_video", McpScopes.Plan, ProjectRole.Member, """{"key":"PART-1","title":"Sweep"}""", ReadOnly: true),
    ];
}
