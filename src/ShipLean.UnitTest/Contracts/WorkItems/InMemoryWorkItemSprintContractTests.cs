using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.UnitTest.Contracts.WorkItems;

[TestFixture]
public class InMemoryWorkItemSprintContractTests : WorkItemSprintContract
{
    private InMemoryWorkItemStore? _store;

    protected override IWorkItemStore CreateStore(IWorkItemRules rules, Guid actorId)
    {
        _store = InMemoryWorkItemArrangement.CreateStore(rules, actorId);
        return _store;
    }

    protected override Task<ArrangedProject> ArrangeProjectAsync()
        => Task.FromResult(InMemoryWorkItemArrangement.Arrange(_store!));

    protected override Task<Guid> ArrangeSprintAsync(ArrangedProject project)
    {
        var id = Guid.NewGuid();
        _store!.AddSprint(new SprintRef(id, $"Sprint {id:N}", SprintStatus.Future));
        return Task.FromResult(id);
    }

    protected override Task TurnSprintsOffAsync(ArrangedProject project)
    {
        _store!.TurnSprintsOff(project.ProjectId);
        return Task.CompletedTask;
    }
}
