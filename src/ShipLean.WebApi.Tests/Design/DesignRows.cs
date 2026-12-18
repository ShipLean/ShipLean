using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Design;

// The two Design › Mock-ups reads and the three Design system routes on SHIP, which has Design on. A member gets in; anyone else gets not_found before the Design gate is asked.
public sealed class DesignRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/design/mockups", ProjectRole.Member),
        new("GET", "api/projects/{projectId:guid}/design/mockups/{itemKey}", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/design/mockups/SHIP-104"),
        new("GET", "api/projects/{projectId:guid}/design/system", ProjectRole.Member),
        new("POST", "api/projects/{projectId:guid}/design/system/read", ProjectRole.Member),
        new("POST", "api/projects/{projectId:guid}/design/system/checks/{checkId}/story", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/design/system/checks/1.1/story"),
    ];
}
