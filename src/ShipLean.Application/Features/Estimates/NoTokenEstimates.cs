using ShipLean.Contracts.Projects;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Estimates;

// TODO: a stand-in that says every project is in points. Replace it with the reader of the project's estimate unit and of the
// work_item_estimates SQL function.
public sealed class NoTokenEstimates : ITokenEstimates
{
    public Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, TokenEstimateDto>?>(null);

    public Task<EstimateUnit> UnitAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult(EstimateUnit.Points);
}
