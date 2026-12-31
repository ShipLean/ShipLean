using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Backlog.Shared;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Reviews;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Notes;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Transport;
using ShipLean.WebApi.Features.Mcp.Writes;

namespace ShipLean.WebApi.Features.Mcp.Tools.Work;

// "I'm on it": find work nobody has taken, take it, report progress, give it back. Work is pulled, never pre-assigned.
[McpServerToolType]
internal sealed class WorkTools(
    ProjectResolver projects,
    ItemResolver items,
    SprintResolver sprints,
    IProjectAccess access,
    ISprintsGate gate,
    StateResolver states,
    IWorkTreeReads tree,
    IWorkItemStore store,
    IStateCatalog catalog,
    StaleWrites writes,
    NoteWriter notes,
    ICurrentUser currentUser,
    AgentBaseUrl baseUrls,
    ITokenEstimates estimates,
    IReviewLog reviews,
    IUsageEvents usage,
    TimeProvider clock,
    BacklogTriage triage)
{
    // The most find_work_to_pick_up lists in a project with sprints off, where the whole backlog is ready work.
    private const int BacklogCap = 25;

    [McpServerTool(Name = "find_work_to_pick_up"), McpScope(McpScopes.Read)]
    [Description("List work nobody has taken yet, top of the stack first. Only unassigned items that have not been started. In a project with sprints on it lists one sprint: the current sprint unless you name one. In a project with sprints off it lists the first 25 of the backlog's stories, bugs and tasks, with no sprint, and says how many more there are; items waiting in Triage are left out, action items are listed only when type is action (no person has approved a new one yet), and naming a sprint is refused with sprints_disabled. Optionally only one type (epic, feature, story, bug, action, task) or only what sits under a parent item such as a story or feature.")]
    public async Task<CallToolResult> FindWorkToPickUp(
        [Description("Project key such as SHIP. Leave out for the person's most recent project.")] string? project = null,
        [Description("current, next or a sprint name. Defaults to current. Leave out in a project with sprints off.")] string? sprint = null,
        [Description("Only this type: epic, feature, story, bug, action or task.")] string? type = null,
        [Description("Only items under this parent, by key such as SHIP-12.")] string? parent = null,
        CancellationToken cancellationToken = default)
    {
        var resolvedProject = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        await access.RequireAsync(resolvedProject.Id, ProjectRole.Member, cancellationToken);
        var sprintsOn = await gate.IsEnabledAsync(resolvedProject.Id, cancellationToken);
        if (!sprintsOn && !string.IsNullOrWhiteSpace(sprint))
        {
            throw ApiException.SprintsDisabled();
        }
        var resolvedSprint = sprintsOn ? await sprints.ResolveAsync(resolvedProject.Id, sprint ?? "current", cancellationToken: cancellationToken) : null;
        var wantedType = string.IsNullOrWhiteSpace(type) ? (WorkItemTypeId?)null : CaptureSupport.ParseType(type, "type");
        Guid? parentId = null;
        if (parent is not null)
        {
            parentId = (await items.ResolveAsync(parent, ProjectRole.Member, resolvedProject.Id, "parent", cancellationToken)).Id;
        }

        var found = await tree.ReadyAsync(resolvedProject.Id, resolvedSprint?.Id, wantedType, parentId, cancellationToken);
        var offered = sprintsOn ? found : await FromBacklogAsync(resolvedProject.Id, found, wantedType, cancellationToken);
        var ready = sprintsOn ? offered : [.. offered.Take(BacklogCap)];
        var more = offered.Count - ready.Count;
        var tokens = await estimates.ForAsync(resolvedProject.Id, [.. ready.Select(i => i.Id)], cancellationToken);
        var baseUrl = await BaseUrlAsync(cancellationToken);
        var result = new FindWorkResult(
            resolvedProject.Key,
            resolvedSprint is null ? McpOpenUrls.TaskBoards(baseUrl, resolvedProject.Key) : McpOpenUrls.Taskboard(baseUrl, resolvedProject.Key, resolvedSprint.Id),
            resolvedSprint?.Name,
            [.. ready.Select(i => new ReadyItem(i.Key, i.Title, i.Type.Name, i.State.Name, tokens is null ? i.Points : null, McpOpenUrls.WorkItem(baseUrl, resolvedProject.Key, i.Key), McpEstimate.From(tokens?[i.Id])))],
            more > 0 ? more : null);
        var verb = more == 1 ? "is" : "are";
        var rest = more > 0 ? $" {more} more {verb} ready after these: narrow with type or parent." : string.Empty;
        return WorkReply.Of(result, $"{result.Items.Count} ready in {result.Sprint ?? result.Project}: {string.Join(", ", result.Items.Select(i => i.Key))}.{rest}");
    }

    // What a project with sprints off offers of its unstarted work. Epics and Features are never in a sprint, so the same types are offered
    // either way. Items in Triage wait for a person, as in the backlogs. A new action item is not approved yet, so it has to be asked for.
    private async Task<IReadOnlyList<WorkTreeItemDto>> FromBacklogAsync(Guid projectId, IReadOnlyList<WorkTreeItemDto> found, WorkItemTypeId? wantedType, CancellationToken cancellationToken)
    {
        string[] types = [.. Enum.GetValues<WorkItemTypeId>().Select(t => t.ToString().ToLowerInvariant())];
        var waiting = await triage.ReadAsync(projectId, types, null, cancellationToken);
        return
        [
            .. found.Where(i => !waiting.Hidden.Contains(i.State.Id) && i.Type.Id is not (WorkItemTypeId.Epic or WorkItemTypeId.Feature)
                && (i.Type.Id != WorkItemTypeId.Action || wantedType == WorkItemTypeId.Action)),
        ];
    }

    [McpServerTool(Name = "pick_up"), McpScope(McpScopes.Write)]
    [Description("Take a work item: assign it to the person and start it, moving it to the first in-progress state of its type, like the Pick up button on the taskboard. Refuses work someone else already has or that is already finished.")]
    public async Task<CallToolResult> PickUp(
        [Description("The work item key, such as SHIP-123.")] string item,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var snapshot = await store.GetAsync(resolved.Id, cancellationToken);
        var allStates = await catalog.ListAsync(snapshot.ProjectId, cancellationToken);
        var category = WorkStates.CategoryOf(allStates, snapshot.StateId);

        if (category is StateCategory.Resolved or StateCategory.Completed or StateCategory.Removed)
        {
            throw ApiException.Validation($"{resolved.Key} is already {category.ToString().ToLowerInvariant()}, so there is nothing to pick up.", "item");
        }
        if (snapshot.AssigneeId is { } owner && owner != currentUser.Id)
        {
            throw ApiException.Conflict($"{resolved.Key} is already assigned to someone else. Work is pulled, not taken over.");
        }

        var changes = new WorkItemChanges
        {
            Assignee = snapshot.AssigneeId == currentUser.Id ? null : new FieldSet<Guid?>(currentUser.Id),
            State = category == StateCategory.Proposed ? new FieldSet<Guid>(WorkStates.First(allStates, snapshot.Type, StateCategory.InProgress).Id) : null,
        };
        var written = changes is { Assignee: null, State: null }
            ? null
            : await writes.PatchAsync(snapshot.Id, snapshot.Key, changes, snapshot.Revision, false, cancellationToken);

        var after = written is null ? snapshot : await store.GetAsync(resolved.Id, cancellationToken);
        var result = new PickUpResult(
            ProjectKey(resolved.Key),
            McpOpenUrls.WorkItem(await BaseUrlAsync(cancellationToken), ProjectKey(resolved.Key), resolved.Key),
            resolved.Key,
            after.Title,
            allStates.Single(s => s.Id == after.StateId).Name,
            after.AssigneeId == currentUser.Id,
            after.Revision,
            written?.Notices ?? []);
        return WorkReply.Of(result, $"{result.Key} is yours and now {result.State}.");
    }

    [McpServerTool(Name = "update_progress"), McpScope(McpScopes.Write)]
    [Description("Report progress on any work item (a Story, Bug, action item, Task or Feature) in one call: move it to a state by name, add a note, add a link (a URL and a title) and adjust its points or estimate. Give at least one. This is the tool that closes a Story or Bug when its work is done: set state to its Completed state, such as Closed, and name the commits in the note. When this finishes the last open task of a story, the answer says so and offers the state to move the story to; it does not move the story itself, so call update_progress again on the story. Closing a Story lists in unreviewed_tasks its tasks with no approved review as their newest one; the Story closes all the same. While an automation's agent holds the item's state, a move is refused with state_locked and nothing is written.")]
    public async Task<CallToolResult> UpdateProgress(
        [Description("The work item key, such as SHIP-123.")] string item,
        [Description("Move to this state, by name (for example In review or Closed). States differ per work item type.")] string? state = null,
        [Description("A comment to leave on the item, written after the change.")] string? note = null,
        [Description("A link to attach, for example the pull request URL (http or https).")] string? link_url = null,
        [Description("The link's title. Defaults to the URL.")] string? link_title = null,
        [Description("New story points.")] decimal? points = null,
        [Description(EstimateArgument.Description + " Empty clears it.")] string? estimate = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var wantsNote = !string.IsNullOrWhiteSpace(note);
        if (string.IsNullOrWhiteSpace(state) && !wantsNote && link_url is null && points is null && estimate is null)
        {
            throw ApiException.Validation("Say what to update: a state, a note, a link, points or an estimate.", "state");
        }
        if (link_url is not null && !(Uri.TryCreate(link_url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
        {
            throw ApiException.Validation("The link must be an http or https URL.", "link_url");
        }

        var newEstimate = EstimateArgument.Change(estimate, "estimate");
        var snapshot = await store.GetAsync(resolved.Id, cancellationToken);
        var target = string.IsNullOrWhiteSpace(state) ? null : await states.ResolveAsync(snapshot.ProjectId, snapshot.Type, state, cancellationToken: cancellationToken);
        if (target?.Category == StateCategory.Removed)
        {
            throw ApiException.Validation("Removing work is not something update_progress does.", "state");
        }

        var linkTitle = string.IsNullOrWhiteSpace(link_title) ? link_url : link_title;
        var changes = new WorkItemChanges
        {
            State = target is { } t && t.Id != snapshot.StateId ? new FieldSet<Guid>(t.Id) : null,
            // Passed on even when it equals the stored value, so the store still refuses the unit the project doesn't take.
            Points = points is null ? null : new FieldSet<decimal?>(points),
            EstimateTokens = newEstimate,
            AddLinks = link_url is null ? [] : [new LinkValue(LinkType.Url, null, null, link_url, linkTitle)],
        };
        var written = changes is { State: null, Points: null, EstimateTokens: null, AddLinks.Count: 0 }
            ? null
            : await writes.PatchAsync(snapshot.Id, snapshot.Key, changes, snapshot.Revision, false, cancellationToken);

        var noteOutcome = wantsNote ? await notes.AddAsync(snapshot.Id, note!, cancellationToken) : null;
        var allStates = await catalog.ListAsync(snapshot.ProjectId, cancellationToken);
        var (lastTaskClosed, parentKey, moveParentTo) = changes.State is not null && target?.Category == StateCategory.Completed
            ? await ClosedLastTaskAsync(snapshot, allStates, cancellationToken)
            : (false, null, null);
        // Only the call that closes it: a Story already in a Completed state is not warned about again.
        var unreviewed = snapshot.Type == WorkItemTypeId.Story && changes.State is not null && target?.Category == StateCategory.Completed
            && WorkStates.CategoryOf(allStates, snapshot.StateId) != StateCategory.Completed
                ? await UnreviewedTasksAsync(snapshot, cancellationToken)
                : [];

        var after = written is null ? snapshot : await store.GetAsync(resolved.Id, cancellationToken);
        var projectKey = ProjectKey(resolved.Key);
        var shown = await estimates.ForAsync(snapshot.ProjectId, [snapshot.Id], cancellationToken);
        var result = new UpdateProgressResult(
            projectKey,
            McpOpenUrls.WorkItem(await BaseUrlAsync(cancellationToken), projectKey, resolved.Key),
            resolved.Key,
            allStates.Single(s => s.Id == after.StateId).Name,
            shown is null ? after.Points : null,
            after.Revision,
            changes.AddLinks.Count > 0,
            noteOutcome?.Added,
            noteOutcome?.Error,
            lastTaskClosed,
            parentKey,
            moveParentTo,
            McpEstimate.From(shown?[snapshot.Id]),
            unreviewed);
        return WorkReply.Of(result, $"{result.Key} is {result.State}." + (result.MoveParentTo is { } parentState ? $" That was the last open task: {result.ParentKey} can move to {parentState} (update_progress on {result.ParentKey})." : string.Empty) + ReviewWarning(unreviewed));
    }

    [McpServerTool(Name = "hand_back"), McpScope(McpScopes.Write)]
    [Description("Give a work item back to the team: unassign it and return it to the first not-started state of its type, with a note saying why or how far it got.")]
    public async Task<CallToolResult> HandBack(
        [Description("The work item key, such as SHIP-123.")] string item,
        [Description("Why it is being handed back, or where it got to. Written as a comment after the change.")] string? note = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var snapshot = await store.GetAsync(resolved.Id, cancellationToken);
        var allStates = await catalog.ListAsync(snapshot.ProjectId, cancellationToken);
        var category = WorkStates.CategoryOf(allStates, snapshot.StateId);
        if (category is StateCategory.Completed or StateCategory.Removed)
        {
            throw ApiException.Validation($"{resolved.Key} is {category.ToString().ToLowerInvariant()}, so there is nothing to hand back.", "item");
        }

        var firstProposed = WorkStates.First(allStates, snapshot.Type, StateCategory.Proposed);
        var changes = new WorkItemChanges
        {
            Assignee = snapshot.AssigneeId is null ? null : new FieldSet<Guid?>(null),
            State = snapshot.StateId == firstProposed.Id ? null : new FieldSet<Guid>(firstProposed.Id),
        };
        var written = changes is { Assignee: null, State: null }
            ? null
            : await writes.PatchAsync(snapshot.Id, snapshot.Key, changes, snapshot.Revision, false, cancellationToken);

        var noteOutcome = string.IsNullOrWhiteSpace(note) ? null : await notes.AddAsync(snapshot.Id, note, cancellationToken);
        var after = written is null ? snapshot : await store.GetAsync(resolved.Id, cancellationToken);
        var projectKey = ProjectKey(resolved.Key);
        var result = new HandBackResult(
            projectKey,
            McpOpenUrls.WorkItem(await BaseUrlAsync(cancellationToken), projectKey, resolved.Key),
            resolved.Key,
            allStates.Single(s => s.Id == after.StateId).Name,
            after.Revision,
            noteOutcome?.Added,
            noteOutcome?.Error);
        return WorkReply.Of(result, $"{result.Key} is back in {result.State}, unassigned.");
    }

    // After closing a task: when it was the last open task of its story or bug, name the parent and the state to offer.
    private async Task<(bool Last, string? ParentKey, string? MoveParentTo)> ClosedLastTaskAsync(WorkItemSnapshot task, IReadOnlyList<StateDto> allStates, CancellationToken cancellationToken)
    {
        if (task.Type != WorkItemTypeId.Task || task.ParentId is not { } parentId || task.ParentType is not { } parentType || !WorkItemTypeRules.IsStoryLevel(parentType))
        {
            return (false, null, null);
        }

        var siblings = await tree.DescendantsAsync(task.ProjectId, parentId, WorkItemTypeId.Task, cancellationToken);
        if (siblings.Any(s => s.State.Category != StateCategory.Completed))
        {
            return (false, null, null);
        }

        var parent = await store.GetAsync(parentId, cancellationToken);
        var offer = WorkStates.CategoryOf(allStates, parent.StateId) is StateCategory.Proposed or StateCategory.InProgress
            ? WorkStates.FirstOrDefault(allStates, parent.Type, StateCategory.Resolved)
            : null;
        return (true, parent.Key, offer?.Name);
    }

    // The keys of the closed Story's tasks, removed ones aside, whose newest logged review isn't approved, by number.
    private async Task<IReadOnlyList<string>> UnreviewedTasksAsync(WorkItemSnapshot story, CancellationToken cancellationToken)
    {
        var tasks = (await tree.DescendantsAsync(story.ProjectId, story.Id, WorkItemTypeId.Task, cancellationToken))
            .Where(t => t.State.Category != StateCategory.Removed)
            .ToList();
        var notApproved = tasks.Count == 0 ? [] : await reviews.NotApprovedAsync([.. tasks.Select(t => t.Id)], cancellationToken);
        var keys = tasks.Where(t => notApproved.Contains(t.Id)).Select(t => t.Key)
            .OrderBy(key => int.Parse(key[(key.LastIndexOf('-') + 1)..], CultureInfo.InvariantCulture))
            .ToList();
        usage.Track(new UsageEvent(
            UsageEventNames.StoryReviewChecked, UsageSurface.Mcp, UsageActor.ForUser(currentUser.Id), story.ProjectId, 1, UsageOutcome.Ok, null, null,
            "tool:update_progress", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Count] = keys.Count }));
        return keys;
    }

    private static string ReviewWarning(IReadOnlyList<string> tasks)
    {
        if (tasks.Count == 0)
        {
            return string.Empty;
        }

        var named = tasks.Count == 1 ? tasks[0] : $"{string.Join(", ", tasks.SkipLast(1))} and {tasks[^1]}";
        return $" No approved review is logged on {named}: log one with log_review, or say in a comment why there is none.";
    }

    private static string ProjectKey(string itemKey) => itemKey[..itemKey.LastIndexOf('-')];

    // The server's own address for open_url: the current request's (this is a tool, not a request handler).
    private async Task<string> BaseUrlAsync(CancellationToken cancellationToken)
        => (await baseUrls.ReadAsync(cancellationToken)).Issuer;
}
