using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Findings;

// The Findings page's read (K11). A member of SHIP gets in; anyone else gets not_found.
public sealed class FindingsAccessRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/findings", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/findings"),
    ];
}
