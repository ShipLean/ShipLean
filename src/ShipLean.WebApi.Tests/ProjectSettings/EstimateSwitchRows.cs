using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.ProjectSettings;

// The counts behind the question a switch of the estimate unit asks first: only who may switch may read them.
public sealed class EstimateSwitchRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{id:guid}/estimate-switch", ProjectRole.Admin),
    ];
}
