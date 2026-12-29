using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Fakes.Estimates;

// ITokenEstimates in memory, for tests. It follows the work_item_estimates SQL function; the same tests run over both.
// Every project is in points until UseTokens, and it knows only the items given to Put.
public sealed class InMemoryTokenEstimates : ITokenEstimates
{
    private readonly HashSet<Guid> _tokenProjects = [];
    private readonly Dictionary<Guid, InMemoryEstimateItem> _items = [];

    public void UseTokens(Guid projectId) => _tokenProjects.Add(projectId);

    public void Put(InMemoryEstimateItem item) => _items[item.Id] = item;

    public Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
        => Task.FromResult(_tokenProjects.Contains(projectId) ? EstimatesOf(projectId, itemIds) : null);

    // The estimates whatever the project's unit, for a caller that can't await, such as the fake store's conflict body.
    public IReadOnlyDictionary<Guid, TokenEstimateDto> EstimatesOf(Guid projectId, IReadOnlyCollection<Guid> itemIds)
    {
        var children = _items.Values.Where(i => i.ProjectId == projectId && i.ParentId is not null).ToLookup(i => i.ParentId!.Value);
        return itemIds.Distinct().ToDictionary(id => id, id => Estimate(projectId, id, children));
    }

    public Task<EstimateUnit> UnitAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult(_tokenProjects.Contains(projectId) ? EstimateUnit.Tokens : EstimateUnit.Points);

    private TokenEstimateDto Estimate(Guid projectId, Guid id, ILookup<Guid, InMemoryEstimateItem> children)
    {
        long? childSum = null;
        long openLeft = 0;
        var unestimated = 0;
        var toWalk = new Stack<InMemoryEstimateItem>(children[id]);
        while (toWalk.TryPop(out var item))
        {
            var live = item.State != StateCategory.Removed;
            if (live && Own(item) is { } estimate)
            {
                childSum = (childSum ?? 0) + estimate;
                openLeft += item.State == StateCategory.Completed ? 0 : estimate;
                continue;
            }

            if (live && Estimable(item) && !HasLiveUnder(item.Id, children))
            {
                unestimated++;
            }

            foreach (var child in children[item.Id].Where(c => c.Id != id))
            {
                toWalk.Push(child);
            }
        }

        var root = _items.TryGetValue(id, out var found) && found.ProjectId == projectId ? found : null;
        return TokenEstimates.From(root is null ? null : Own(root), root?.State is StateCategory.Completed or StateCategory.Removed, childSum, openLeft, unestimated);
    }

    private static bool Estimable(InMemoryEstimateItem item) => item.Type is not (WorkItemTypeId.Bau or WorkItemTypeId.Meeting);

    private static long? Own(InMemoryEstimateItem item) => Estimable(item) ? item.EstimateTokens : null;

    private static bool HasLiveUnder(Guid id, ILookup<Guid, InMemoryEstimateItem> children)
        => children[id].Any(c => c.State != StateCategory.Removed || HasLiveUnder(c.Id, children));
}
