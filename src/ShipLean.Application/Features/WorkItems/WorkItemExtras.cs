using Agoda.IoC.Core;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Inspection;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Reads.Tree;

namespace ShipLean.Application.Features.WorkItems;

// An Epic's, Feature's or Story's roll-up counts (a Story's are its tasks; Epics and Features leave tasks out, as the backlog does) and
// what waits on the caller. Every type gets InspectionEnabled. Other types keep [] and null. A read with no signed-in user (ICurrentUser.Id throws then) gets no NeedsYou.
// The state lock is filled on every type an automation can run on, for one item and for a list, signed in or not.
[RegisterPerRequest]
public sealed class WorkItemExtras(IWorkTreeReads reads, INeedsYouCounts counts, ICurrentUser currentUser, IInspectionFlag inspection, IStateLockReads stateLocks) : IWorkItemExtras
{
    // One lock query for the whole list. Types whose boards have no Automations (Epics, tasks) are left out of it.
    public async Task<IReadOnlyList<WorkItemDto>> ApplyListAsync(IReadOnlyList<WorkItemDto> items, CancellationToken cancellationToken)
    {
        var locks = await stateLocks.ForItemsAsync([.. items.Where(i => TransitionStates.BoardLevel(i.Type.Id) is not null).Select(i => i.Id)], cancellationToken);
        return locks.Count == 0 ? items : [.. items.Select(i => i with { StateLock = locks.GetValueOrDefault(i.Id) })];
    }

    public async Task<WorkItemDto> ApplyAsync(WorkItemDto item, CancellationToken cancellationToken)
    {
        item = item with { InspectionEnabled = await inspection.IsOnAsync(item.ProjectId, cancellationToken) };
        item = (await ApplyListAsync([item], cancellationToken))[0];
        if (item.Type.Id is not (WorkItemTypeId.Epic or WorkItemTypeId.Feature or WorkItemTypeId.Story))
        {
            return item;
        }
        var isStory = item.Type.Id == WorkItemTypeId.Story;
        var rollups = (await reads.RollupsAsync(item.ProjectId, [item.Id], null, cancellationToken))
            .Where(r => isStory ? r.Type == WorkItemTypeId.Task : r.Type != WorkItemTypeId.Task)
            .Select(RollupCountDto.From)
            .ToList();
        NeedsYouDto? needsYou = null;
        if (CallerId() is { } userId)
        {
            needsYou = (await counts.ForItemsAsync(userId, [item.Id], cancellationToken)).GetValueOrDefault(item.Id);
        }
        return item with { Rollups = rollups, NeedsYou = needsYou };
    }

    private Guid? CallerId()
    {
        try
        {
            return currentUser.Id;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
