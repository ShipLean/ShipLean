using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Taskboard;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Fakes.Taskboard;

// TODO: replace with the real No Feature board read and moves over the project's parentless work.
[RegisterPerRequest]
public sealed class FakeNoFeatureBoard(IProjectAccess access)
{
    public async Task<NoFeatureBoardViewDto> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var state = new StateRef(new Guid("0fa4e000-0000-7000-8000-000000000002"), "New", StateCategory.Proposed);
        var task = new CardDto(
            new Guid("0fa4e000-0000-7000-8000-000000000003"), "SHIP-182", new TypeRef(WorkItemTypeId.Task, "Task"), "Rotate staging TLS certificates",
            state, null, null, null, false, null, [], [], false, null, [], 1, null);
        IReadOnlyList<TaskboardCellDto> cells = [new TaskboardCellDto(state.Id, [task])];
        return new NoFeatureBoardViewDto(
            new Guid("0fa4e000-0000-7000-8000-000000000004"), FakeTaskBoards.NoFeature, [new TaskboardColumnDto(state, 1)],
            [new TaskboardRowDto(null, false, cells)], [new TaskboardPersonRowDto(null, 1, cells)], [], [], [], new CardAnnotationsJson(true, false, false, false));
    }

    // Answers success and writes nothing. A loose task stays parentless, so the reply names no parent.
    public async Task<TaskboardMoveOutcome> MoveAsync(Guid projectId, TaskboardMoveRequest request, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var written = new WriteResult(request.TaskId, "SHIP-182", request.ExpectedRevision + 1, [], []);
        return new TaskboardMoveOutcome(new TaskboardMoveResultDto(written, null, false), null);
    }
}
