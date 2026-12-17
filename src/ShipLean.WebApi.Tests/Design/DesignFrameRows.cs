using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Design;

// The frame route on SHIP, which has Design on: a member mints a token; anyone else gets not_found before the Design gate is asked.
public sealed class DesignFrameRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("POST", "api/projects/{projectId:guid}/design/mockups/{itemKey}/frame", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/design/mockups/SHIP-104/frame"),
    ];
}
