using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Demos;

// The sprint demo, demo settings and demo brand routes at their least role. The anonymous upload, logo-download and asset link routes are on RouteAllowList.
public sealed class DemoAccessSweepRows : IAccessSweepRows
{
    private static readonly string Assets = $"api/projects/{SeedIds.Projects.Ship}/demo-assets";

    private const string AssetId = "00000a55-0000-4000-8000-000000000001";

    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/sprints/{id:guid}/demo", ProjectRole.Member, Url: $"api/sprints/{SeedIds.Sprints.Sprint22}/demo"),
        new("POST", "api/sprints/{id:guid}/demo", ProjectRole.Member, Url: $"api/sprints/{SeedIds.Sprints.Sprint22}/demo"),
        new("POST", "api/sprints/{id:guid}/demo/youtube/retry", ProjectRole.Member, Url: $"api/sprints/{SeedIds.Sprints.Sprint22}/demo/youtube/retry"),
        new("GET", "api/projects/{id:guid}/demo-settings", ProjectRole.Member),
        new("PUT", "api/projects/{id:guid}/demo-settings", ProjectRole.Admin, Body: """{"automatic":false,"environment":null}"""),
        new("GET", "api/projects/{id:guid}/demo-brand/logo", ProjectRole.Member),
        new("PUT", "api/projects/{id:guid}/demo-brand/logo", ProjectRole.Admin),
        new("DELETE", "api/projects/{id:guid}/demo-brand/logo", ProjectRole.Admin),
        new("PUT", "api/projects/{id:guid}/demo-brand/tokens", ProjectRole.Admin, Body: """{"tokens":null}"""),
        new("POST", "api/projects/{id:guid}/demo-assets", ProjectRole.Admin),
        new("PUT", "api/projects/{id:guid}/demo-assets/{assetId:guid}", ProjectRole.Admin, Url: $"{Assets}/{AssetId}"),
        new("DELETE", "api/projects/{id:guid}/demo-assets/{assetId:guid}", ProjectRole.Admin, Url: $"{Assets}/{AssetId}"),
        new("POST", "api/projects/{id:guid}/demo-assets/{assetId:guid}/restore", ProjectRole.Admin, Url: $"{Assets}/{AssetId}/restore"),
        // The content row's allowed leg refuses a 404, so it needs a real asset of SHIP (AllowedSweepTests seeds one, as it does the demo logo) and the store that opens files.
        new("GET", "api/projects/{id:guid}/demo-assets/{assetId:guid}/content", ProjectRole.Member, Url: $"{Assets}/{AssetId}/content"),
    ];
}
