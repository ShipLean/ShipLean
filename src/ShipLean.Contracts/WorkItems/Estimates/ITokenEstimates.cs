using ShipLean.Contracts.Projects;

namespace ShipLean.Contracts.WorkItems.Estimates;

public interface ITokenEstimates
{
    // Null when the project estimates in points. Otherwise one entry for every id asked for.
    Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default);

    Task<EstimateUnit> UnitAsync(Guid projectId, CancellationToken cancellationToken = default);
}
