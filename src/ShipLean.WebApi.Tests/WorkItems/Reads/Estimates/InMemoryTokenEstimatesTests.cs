using ShipLean.Application.Fakes.Estimates;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Estimates;

[TestFixture]
public class InMemoryTokenEstimatesTests : TokenEstimatesContract
{
    private readonly InMemoryTokenEstimates _estimates = new();
    private readonly Dictionary<Guid, InMemoryEstimateItem> _added = [];

    protected override ITokenEstimates Estimates => _estimates;

    protected override Task<Guid> ArrangeProjectAsync(bool tokens = true)
    {
        var id = Guid.NewGuid();
        if (tokens)
        {
            _estimates.UseTokens(id);
        }

        return Task.FromResult(id);
    }

    protected override Task<Guid> AddAsync(
        Guid projectId, WorkItemTypeId type, Guid? parentId = null, long? estimate = null, StateCategory state = StateCategory.Proposed)
    {
        var id = Guid.NewGuid();
        _added[id] = new InMemoryEstimateItem(projectId, id, parentId, type, state, estimate);
        _estimates.Put(_added[id]);
        return Task.FromResult(id);
    }

    protected override Task MoveUnderAsync(Guid itemId, Guid parentId)
    {
        _estimates.Put(_added[itemId] with { ParentId = parentId });
        return Task.CompletedTask;
    }
}
