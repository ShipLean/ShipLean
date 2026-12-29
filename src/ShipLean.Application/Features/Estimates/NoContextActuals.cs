using System.Data.Common;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Estimates;

// TODO: a stand-in that stores nothing and knows nothing; the store over task_context_report replaces it.
public sealed class NoContextActuals : IContextActuals
{
    public Task RecordAsync(Guid taskId, ContextReport report, DbTransaction transaction, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<IReadOnlyDictionary<Guid, ContextReport>> ForAsync(IReadOnlyCollection<Guid> taskIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, ContextReport>>(new Dictionary<Guid, ContextReport>());

    public Task<IReadOnlyDictionary<string, RoleMedian>> MediansAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<string, RoleMedian>>(new Dictionary<string, RoleMedian>());
}
