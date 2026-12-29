using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Videos;

// PART is the seeded project Joel is not in. publish_video and delete_video are called without a plan, so they only preview.
public sealed class VideoMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("publish_video", McpScopes.Plan, ProjectRole.Member, """{"key":"PART-1","title":"Sweep"}""", ReadOnly: true),
        new("delete_video", McpScopes.Plan, ProjectRole.Admin, """{"key":"PART-1"}""", ReadOnly: true),
        new("set_video_visibility", McpScopes.Plan, ProjectRole.Admin, """{"key":"PART-1","visibility":"private"}""", ReadOnly: true),
    ];
}
