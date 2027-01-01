using ShipLean.Application.Fakes.Estimates;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Markdown;
using ShipLean.Application.WorkItems;
using ShipLean.Application.WorkItems.History;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.Fakes.WorkItems;

// Builds the read shapes (WorkItemDto, RevisionDto, ConflictDto) from the fake's stored snapshots and the arranged
// users and sprints.
internal sealed class InMemoryDtoBuilder(
    InMemoryWorld world,
    IReadOnlyDictionary<Guid, UserRef> users,
    IReadOnlyDictionary<Guid, SprintRef> sprints,
    MarkdownRenderer renderer,
    TimeProvider time,
    IViewerZone viewerZone,
    Func<Guid, bool> estimatesInTokens)
{
    private static readonly Dictionary<WorkItemTypeId, string> TypeNames = new()
    {
        [WorkItemTypeId.Epic] = "Epic",
        [WorkItemTypeId.Feature] = "Feature",
        [WorkItemTypeId.Story] = "User Story",
        [WorkItemTypeId.Bug] = "Bug",
        [WorkItemTypeId.Task] = "Task",
        [WorkItemTypeId.Action] = "Action item",
        [WorkItemTypeId.Bau] = "BAU",
        [WorkItemTypeId.Meeting] = "Meeting",
    };

    public ConflictDto Conflict(WorkItemSnapshot current, int expectedRevision)
    {
        var theirs = world.Revisions[current.Id]
            .Where(r => r.Rev > expectedRevision)
            .OrderByDescending(r => r.Rev)
            .Select(Revision)
            .ToList();
        return new ConflictDto("This work item was changed by someone else.", ApiErrorCodes.Conflict, WithEstimates(Item(current)), theirs);
    }

    // As the real reads do it, from what the fake store holds. Item is built without estimates.
    private WorkItemDto WithEstimates(WorkItemDto item)
    {
        if (!estimatesInTokens(item.ProjectId))
        {
            return item;
        }

        var estimates = new InMemoryTokenEstimates();
        var project = world.Projects[item.ProjectId];
        foreach (var stored in world.Items.Values.Where(i => i.ProjectId == item.ProjectId))
        {
            estimates.Put(new InMemoryEstimateItem(
                stored.ProjectId, stored.Id, stored.ParentId, stored.Type, State(project, stored.StateId).Category, stored.EstimateTokens));
        }

        var forItems = estimates.EstimatesOf(item.ProjectId, [.. item.Children.Select(c => c.Id).Prepend(item.Id)]);
        return WorkItemReads.WithEstimates(item, forItems);
    }

    public RevisionDto Revision(RevisionSnapshot revision) => new(
        revision.Rev,
        UserOrNull(revision.ChangedBy),
        revision.ChangedAt,
        DisplayDate.Relative(revision.ChangedAt, time.GetUtcNow(), viewerZone.Zone),
        revision.Origin,
        [.. revision.Changes.Select(EstimateHistoryLabels.Labelled)],
        revision.AgentName,
        revision.Webhook);

    public WorkItemDto Item(WorkItemSnapshot item)
    {
        var project = world.Projects[item.ProjectId];
        var description = renderer.Render(item.Description);
        var repro = renderer.Render(item.ReproSteps);
        return new WorkItemDto(
            item.Id,
            item.ProjectId,
            item.Key,
            item.Number,
            TypeRef(item.Type),
            item.Title,
            description.Markdown,
            description.Html,
            item.AcceptanceCriteria,
            repro.Markdown,
            repro.Html,
            item.Severity,
            item.FoundBeforeRelease,
            State(project, item.StateId),
            UserOrNull(item.AssigneeId),
            UserOrNull(item.CreatedBy),
            UserOrNull(item.ChangedBy),
            item.SprintId is { } sprint ? sprints[sprint] : null,
            item.Priority,
            item.Points,
            item.ParentId is { } parent ? Parent(world.Items[parent]) : null,
            item.Tags,
            new BoardPositionDto(item.ColumnId, item.ColumnDone, item.LaneId, item.ColumnOrder),
            item.BacklogOrder,
            item.Links.Select(Link).ToList(),
            [],
            Children(item, project),
            item.OriginalSystem,
            item.Revision,
            item.CreatedAt,
            DisplayDate.Relative(item.CreatedAt, time.GetUtcNow(), viewerZone.Zone),
            item.ChangedAt,
            DisplayDate.Relative(item.ChangedAt, time.GetUtcNow(), viewerZone.Zone),
            item.Goal,
            item.StatusLine,
            item.StatusVerifiedAt is { } verified
                ? new StatusVerifiedDto(
                    verified, DisplayDate.Relative(verified, time.GetUtcNow(), viewerZone.Zone), StatusVerifiedDto.IsStale(verified, time.GetUtcNow()),
                    UserOrNull(item.StatusVerifiedBy), item.StatusVerifiedAgent, item.StatusVerifiedVia)
                : null,
            item.Slug,
            item.StartedOn,
            item.StartedOn is { } started ? DisplayDate.ShortDay(DisplayDate.StartOfDay(started, viewerZone.Zone), time.GetUtcNow(), viewerZone.Zone) : null,
            item.Health,
            item.HealthSetAt is { } healthSet ? new HealthSetDto(healthSet, DisplayDate.Relative(healthSet, time.GetUtcNow(), viewerZone.Zone), UserOrNull(item.HealthSetBy), item.HealthSetAgent) : null,
            FeatureMeasureView.Of(item.Measure, time.GetUtcNow(), viewerZone.Zone),
            Rollups(item, project),
            // TODO: count open asks for NeedsYou; the fake has no asks, so nothing waits on anyone.
            null,
            // TODO: true when Inspection is on for the instance and the project.
            false);
    }

    // The descendants of an Epic, Feature or Story by type, at any depth: a Story's are its tasks and an Epic's or Feature's leave tasks out. Closed is the Completed category;
    // Removed ones are not counted. The fake has no sprint dates, so the sprint splits are 0.
    private List<RollupCountDto> Rollups(WorkItemSnapshot item, InMemoryProject project)
    {
        if (item.Type is not (WorkItemTypeId.Epic or WorkItemTypeId.Feature or WorkItemTypeId.Story))
        {
            return [];
        }
        var below = new List<WorkItemSnapshot>();
        var pending = new Queue<Guid>([item.Id]);
        while (pending.Count > 0)
        {
            var parent = pending.Dequeue();
            foreach (var child in world.Items.Values.Where(i => i.ParentId == parent))
            {
                below.Add(child);
                pending.Enqueue(child.Id);
            }
        }
        return [.. below
            .Select(i => (i.Type, project.States.First(s => s.Id == i.StateId).Category))
            .Where(x => x.Category != StateCategory.Removed && (item.Type == WorkItemTypeId.Story || x.Type != WorkItemTypeId.Task))
            .GroupBy(x => x.Type)
            .Select(g => new RollupCountDto(g.Key, g.Count(x => x.Category != StateCategory.Completed), g.Count(x => x.Category == StateCategory.Completed), 0, 0,
                g.Count(x => x.Category is StateCategory.InProgress or StateCategory.Resolved)))];
    }

    private static TypeRef TypeRef(WorkItemTypeId type) => new(type, TypeNames[type]);

    private static StateRef State(InMemoryProject project, Guid id)
    {
        var state = project.States.First(s => s.Id == id);
        return new StateRef(state.Id, state.Name, state.Category);
    }

    private UserRef? UserOrNull(Guid? id) => id is { } value && users.TryGetValue(value, out var user) ? user : null;

    private static ParentRefDto Parent(WorkItemSnapshot parent) => new(parent.Id, parent.Key, TypeRef(parent.Type), parent.Title);

    private LinkDto Link(LinkSnapshot link)
    {
        var value = link.Value;
        var target = value.WorkItemId is { } id ? world.Items[id] : null;
        return new LinkDto(link.Id, value.Type, value.WorkItemId, target?.Key, target?.Title ?? value.Title, value.Url);
    }

    private List<ChildSummaryDto> Children(WorkItemSnapshot item, InMemoryProject project)
        => world.Items.Values
            .Where(child => child.ParentId == item.Id)
            .OrderBy(child => child.BacklogOrder, StringComparer.Ordinal)
            .Select(child => new ChildSummaryDto(
                child.Id, child.Key, TypeRef(child.Type), child.Title, State(project, child.StateId), UserOrNull(child.AssigneeId), child.Points, child.SprintId is { } sprint ? sprints[sprint] : null))
            .ToList();
}
