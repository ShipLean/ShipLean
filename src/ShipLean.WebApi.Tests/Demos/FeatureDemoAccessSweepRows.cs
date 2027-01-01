using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Demos;

// A Feature's demo routes. SHIP-103 is a seeded Feature.
public sealed class FeatureDemoAccessSweepRows : IAccessSweepRows
{
    private const string Route = "api/projects/{projectId:guid}/work-items/by-key/{itemKey}/demo";

    private static readonly string Url = $"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/SHIP-103/demo";

    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", Route, ProjectRole.Member, Url: Url),
        new("POST", Route, ProjectRole.Member, Url: Url),
        new("POST", $"{Route}/youtube/retry", ProjectRole.Member, Url: $"{Url}/youtube/retry"),
    ];
}
