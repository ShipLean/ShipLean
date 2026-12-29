using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.UnitTest.Contracts.WorkItems;

[TestFixture]
public class InMemoryWorkItemEstimateContractTests : WorkItemEstimateContract
{
    private ShipLean.Application.Fakes.WorkItems.InMemoryWorkItemStore? _store;

    protected override IWorkItemStore CreateStore(IWorkItemRules rules, Guid actorId)
    {
        _store = InMemoryWorkItemArrangement.CreateStore(rules, actorId);
        return _store;
    }

    protected override Task<ArrangedProject> ArrangeProjectAsync()
        => Task.FromResult(InMemoryWorkItemArrangement.Arrange(_store!));

    protected override Task UseTokensAsync(Guid projectId)
    {
        _store!.UseTokens(projectId);
        return Task.CompletedTask;
    }
}
