using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Usage.Web;

public sealed class BoardLinkSweepRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("POST", "api/projects/{id:guid}/usage/board-opened-from-item", ProjectRole.Member,
            Body: """{"from":"epicFields"}"""),
    ];
}
