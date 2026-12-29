using System.Data.Common;

namespace ShipLean.Contracts.WorkItems.Estimates;

// What tasks really used, one stored row per report.
public interface IContextActuals
{
    Task RecordAsync(Guid taskId, ContextReport report, DbTransaction transaction, CancellationToken cancellationToken = default);

    // A task's actual: of its reports, the largest measured one, else the largest guess. Missing when it never reported one.
    Task<IReadOnlyDictionary<Guid, ContextReport>> ForAsync(IReadOnlyCollection<Guid> taskIds, CancellationToken cancellationToken = default);

    // By model role, over the project's last 30 finished tasks of that role with a measured number. A role with fewer than 10 is left out.
    Task<IReadOnlyDictionary<string, RoleMedian>> MediansAsync(Guid projectId, CancellationToken cancellationToken = default);
}
