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
        CardDto Card(int number, string key, WorkItemTypeId type, string typeName, string title, decimal? points) => new(
            new Guid($"0fa4e000-0000-7000-8000-{number:d12}"), key, new TypeRef(type, typeName), title, state, null, points, null, false, null, [], [],
            false, null, [], 1, null);
        IReadOnlyList<TaskboardCellDto> tasks =
        [
            new TaskboardCellDto(state.Id,
            [
                Card(3, "SHIP-182", WorkItemTypeId.Task, "Task", "Rotate staging TLS certificates", null),
                Card(5, "SHIP-183", WorkItemTypeId.Task, "Task", "Update the on-call runbook", null),
            ]),
        ];
        var bug = Card(6, "SHIP-190", WorkItemTypeId.Bug, "Bug", "Favicon missing on receipts", 2);
        return new NoFeatureBoardViewDto(
            new Guid("0fa4e000-0000-7000-8000-000000000004"), FakeTaskBoards.NoFeature, [new TaskboardColumnDto(state, 2)],
            [new TaskboardRowDto(bug, false, [new TaskboardCellDto(state.Id, [])]), new TaskboardRowDto(null, false, tasks)],
            [new TaskboardPersonRowDto(null, 2, tasks)], [], [], [], new CardAnnotationsJson(true, false, false, false));
    }

    // Answers success and writes nothing. A loose task stays parentless, so the reply names no parent.
    public async Task<TaskboardMoveOutcome> MoveAsync(Guid projectId, TaskboardMoveRequest request, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var written = new WriteResult(request.TaskId, "SHIP-182", request.ExpectedRevision + 1, [], []);
        return new TaskboardMoveOutcome(new TaskboardMoveResultDto(written, null, false), null);
    }
}
