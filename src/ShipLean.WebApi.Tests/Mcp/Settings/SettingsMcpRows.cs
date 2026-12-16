using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// PART is the seeded project Joel is not in; a key no member can see answers as one that does not exist.
public sealed class SettingsMcpRows : IMcpSweepRows
{
    public IEnumerable<McpSweepRow> Rows =>
    [
        new("project_settings", McpScopes.Read, ProjectRole.Member, """{"project":"PART"}""", ReadOnly: true),
        new("update_project_settings", McpScopes.Plan, ProjectRole.Admin, """{"project":"PART","demos":{"automatic":true}}""", ReadOnly: true),
        new("check_youtube_channel", McpScopes.Plan, ProjectRole.Admin, """{"project":"PART","visibility":"unlisted"}""", ReadOnly: true),
    ];
}
