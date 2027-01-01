using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Taskboard;

// The Task boards list, the No Feature board and its moves. A member of SHIP gets in; anyone else gets not_found. The move row
// sends SHIP-182, a seeded loose task, with a stale revision, so it answers 409 without writing.
public sealed class TaskBoardsRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/task-boards", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/task-boards"),
        new("GET", "api/projects/{projectId:guid}/no-feature-board", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/no-feature-board"),
        new("POST", "api/projects/{projectId:guid}/no-feature-board/moves", ProjectRole.Member,
            Body: $$"""{"taskId":"{{SeedIds.WorkItems.Ship182}}","expectedRevision":0,"stateId":"{{SeedIds.States.Ship.TaskNew}}","row":null,"beforeItemId":null}""",
            Url: $"api/projects/{SeedIds.Projects.Ship}/no-feature-board/moves"),
    ];
}
