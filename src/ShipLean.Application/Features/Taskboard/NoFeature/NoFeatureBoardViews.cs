using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Boards;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Reads.Tree;

namespace ShipLean.Application.Features.Taskboard.NoFeature;

// The board of the work with no Feature (NoFeatureWork): the Taskboard grid, with the parentless stories and bugs as rows,
// open first then closed as on the Feature board, and the loose tasks in a last row that is there even when empty. A
// Removed parent is not shown on a card. Callers read it as a member.
[RegisterPerRequest]
public sealed class NoFeatureBoardViews(
    IProjectAccess access, IBoardSettingsStore boards, IWorkTreeReads tree, NoFeatureWork work, TaskboardTasks tasks, TaskboardCards cards)
{
    public async Task<NoFeatureBoardViewDto> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var summary = (await boards.ListAsync(projectId, cancellationToken)).FirstOrDefault(b => b.Level == BoardLevel.Taskboard)
            ?? throw ApiException.NotFound("The project has no Taskboard.");
        var board = await boards.GetAsync(summary.Id, cancellationToken);

        var items = await work.ReadAsync(projectId, cancellationToken);
        var parents = (await tree.StackAsync(projectId, StackLevel.Requirement, null, true, cancellationToken))
            .Where(row => items.StoryIds.Contains(row.Id))
            .OrderBy(row => row.State.Category == StateCategory.Completed)
            .Select(row => row with { Parent = null })
            .ToList();
        var parentIds = parents.Select(row => row.Id).ToList();
        var taskRows = await tasks.ForNoFeatureAsync(projectId, parentIds, items.LooseTaskIds, cancellationToken);
        var rollups = await tree.RollupsAsync(projectId, parentIds, null, cancellationToken);
        var byId = await cards.BuildAsync(projectId, [.. parents, .. taskRows], rollups, board.Settings, cancellationToken);

        var states = TaskboardGrid.TaskStates(board);
        var taskCards = taskRows.Select(row => byId[row.Id]).ToList();
        var tasksByParent = taskCards.Where(t => t.Parent is not null).ToLookup(t => t.Parent!.Id);
        var rows = parents.Select(parent => TaskboardGrid.Row(parent, tasksByParent[parent.Id].ToList(), states, byId)).ToList();
        rows.Add(new TaskboardRowDto(null, false, TaskboardGrid.Cells(taskCards.Where(t => t.Parent is null).ToList(), states)));

        return new NoFeatureBoardViewDto(
            board.Id, items.Summary, TaskboardGrid.Columns(states, taskCards), rows,
            TaskboardGrid.PeopleRows(TaskboardGrid.InRowOrder(taskCards, parentIds), states), TaskboardGrid.ParentStates(board),
            board.Settings.StyleRules, board.Settings.CardFields, board.Settings.Annotations);
    }
}
