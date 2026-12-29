using ShipLean.Application.Fakes.Estimates;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Estimates;

[TestFixture]
public class InMemoryTokenEstimatesTests : TokenEstimatesContract
{
    private readonly InMemoryTokenEstimates _estimates = new();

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
        _estimates.Put(new InMemoryEstimateItem(projectId, id, parentId, type, state, estimate));
        return Task.FromResult(id);
    }
}
