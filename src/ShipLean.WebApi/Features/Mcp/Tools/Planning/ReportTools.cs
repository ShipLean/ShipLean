using System.ComponentModel;
using System.Data.Common;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Npgsql;
using ShipLean.Application.Features.Mcp.Planning.Reads;
using ShipLean.Application.Features.Mcp.Planning.Tree;
using ShipLean.Application.Markdown;
using ShipLean.Application.Plans;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Links;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Planning.Reports;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Code;
using ShipLean.WebApi.Features.Mcp.Tools.Work;
using ShipLean.WebApi.Features.Mcp.Writes;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

[McpServerToolType]
internal sealed class ReportTools(
    ItemResolver items,
    IAgentAddresses addresses,
    IPlanReads plans,
    IWorkItemStore store,
    IStateCatalog catalog,
    ICommentStore comments,
    ILinkCards linkCards,
    IWorkItemTreeWriter treeWriter,
    StaleWrites writes,
    ICodeComments codeComments,
    ITaskCommits taskCommits,
    IRepoAddresses repoAddresses,
    ICurrentAgent agent,
    ICurrentUser currentUser,
    IProjectEvents events,
    IContextActuals actuals,
    NpgsqlDataSource dataSource,
    TimeProvider clock)
{
    [McpServerTool(Name = "report_task"), McpScope(McpScopes.Write)]
    [Description("Hand in the report for a task of a plan when you stop work on it, in the shape its brief asks for. The report lands as a comment on the task, its commits are added to the task's Changes (each commit with repo and its full sha), the pull request becomes a link on it, and the task moves on. A commit that cannot be added, because its repository is unreadable or the commit is missing, stays a link and is listed in commits_not_added. While the code host is limiting ShipLean's requests, commits it would not read yet are listed in commits_queued and put on the task on their own within minutes: don't send them again. answered_comments replies to open code comments and resolves them. Done needs tests_run (a done report without it is refused with nothing written) and moves it to the first Completed state. The report comment and the state move are saved together: if the comment can't be written, the task stays where it was. Blocked unassigns it and returns it to the first Proposed state, with your reason. Partial leaves it as it is, or moves it to the first InProgress state if it has not started or was Completed. Each left_undone item becomes an orphan task. A report on a Completed task is accepted: done leaves it there, blocked and partial reopen it. Send it once per stop, done or not. At most 25 commits and 25 left_undone items a call.")]
    public async Task<CallToolResult> ReportTask(
        [Description("The task's key, such as SHIP-12.")] string item,
        [Description("done, blocked or partial.")] string status,
        [Description("The commits you pushed, in order. Left out means none.")] IReadOnlyList<ReportCommit>? commits = null,
        [Description("The pull request's URL, when there is one.")] string? pr_url = null,
        [Description("Each test command you ran, with its pass and fail counts and how long it took. Required for done; otherwise left out means none.")] IReadOnlyList<string>? tests_run = null,
        [Description("The acceptance tests that define done, each with pass or fail. Left out means none.")] IReadOnlyList<string>? acceptance_tests = null,
        [Description("The open code comments on the task you answered, each with its id and a reply. Each is replied to and resolved; an id that is not on the task fails the report with nothing written.")] IReadOnlyList<AnsweredComment>? answered_comments = null,
        [Description("Config files you changed and why.")] string? config_files_changed = null,
        [Description("Red tests, each with the task that owns it.")] string? red_tests = null,
        [Description("The largest your context got, in thousands of tokens.")] int? context_used_k = null,
        [Description("Your context at your first model call, in thousands of tokens. Needs context_used_k. Left out means you don't know.")] int? context_start_k = null,
        [Description("True when context_used_k was read from a transcript's token usage; false means it is a guess.")] bool context_measured = false,
        [Description("How many times your context was compacted, 0 if none. Needs context_used_k. Left out means you don't know.")] int? compactions = null,
        [Description("The types, tools and signatures you added that others build on.")] string? public_surface = null,
        [Description("Decisions a later task would otherwise have to rediscover.")] string? decisions = null,
        [Description("What cost you time.")] string? gotchas = null,
        [Description("What you left undone, each with why. Left out means none.")] IReadOnlyList<string>? left_undone = null,
        [Description("Temporary behaviour you left in, what it stands in for and what replaces it.")] string? temporary_behaviour = null,
        [Description("A constraint of the brief you could not meet, and why.")] string? constraint_not_met = null,
        CancellationToken cancellationToken = default)
    {
        var target = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var projectKey = PlanningReply.ProjectKeyOf(target.Key);
        var parsedStatus = ReportChecks.ParseStatus(status);
        var commitList = commits ?? [];
        var undone = ReportChecks.LeftUndone(left_undone);
        ReportChecks.CheckLinks(commitList, pr_url);
        var commitTimes = ReportChecks.CommitTimes(commitList, clock.GetUtcNow());
        ReportChecks.CheckLists(tests_run, acceptance_tests);
        ReportChecks.CheckDoneHasTests(parsedStatus, tests_run);
        var answers = ReportChecks.Answers(answered_comments);
        var context = ReportChecks.Context(context_used_k, context_start_k, context_measured, compactions);
        var blockedReason = parsedStatus == ReportStatus.Blocked ? ReportChecks.BlockedReason(constraint_not_met, undone) : null;

        var (tree, taskId) = await plans.TreeOfAsync(target.Id, cancellationToken);
        var story = tree.Stories.FirstOrDefault(s => s.Tasks.Any(t => t.Id == taskId))
            ?? throw ApiException.Validation($"{target.Key} is not a task of a plan, and only a task can be reported.", "item");
        var task = story.Tasks.Single(t => t.Id == taskId);
        var snapshot = await store.GetAsync(taskId, cancellationToken);
        var allStates = await catalog.ListAsync(snapshot.ProjectId, cancellationToken);
        var category = WorkStates.CategoryOf(allStates, snapshot.StateId);
        if (category == StateCategory.Removed)
        {
            throw ApiException.Validation($"{target.Key} is {category.ToString().ToLowerInvariant()}, so it takes no reports.", "item");
        }

        var fields = new ReportFields(
            tests_run ?? [], acceptance_tests ?? [], config_files_changed, red_tests, context, public_surface, decisions, gotchas, undone, temporary_behaviour, constraint_not_met);
        var resolved = await ResolveCommitsAsync(commitList, commitTimes, cancellationToken);
        var report = ReportBody.Build(parsedStatus, blockedReason, [.. resolved.Select(r => new ReportCommitLine(r.Sha, r.Input.Subject, r.Url ?? r.Input.Repo!.Trim()))], pr_url, fields);
        if (report.Length > MarkdownRenderer.MaxLength)
        {
            throw ApiException.Validation($"The report is too long: {report.Length:N0} characters, the limit is {MarkdownRenderer.MaxLength:N0}.");
        }

        // Answers first (atomic: a refusal writes nothing, and an empty list is skipped because it always publishes), then
        // commits, links and orphans, each safe to send again (commits the task has and orphans it has are skipped). Then the
        // report comment, the context numbers and the state move in one transaction: the task never moves without its report, and a call that fails
        // part-way leaves the task where it was and can be sent again. Superseding the earlier reports comes last; a later
        // report supersedes any it missed.
        if (answers.Count > 0)
        {
            await codeComments.AnswerAsync(taskId, answers, cancellationToken);
        }
        var (commitsAdded, notAdded, queued) = await AddCommitsAsync(taskId, resolved, cancellationToken);
        var linksAdded = await AddLinksAsync(taskId, notAdded, pr_url, cancellationToken);
        var orphans = await AddOrphansAsync(snapshot.ProjectId, story, task, undone, cancellationToken);

        var changes = StateMove(parsedStatus, snapshot, allStates, category);
        CommentDto? written = null;
        async Task WriteReportAsync(DbTransaction transaction, CancellationToken ct)
        {
            written = await comments.AddInTransactionAsync(taskId, new CommentCreate(report), AgentStamp.Of(agent), currentUser.Id, transaction, ct);
            if (context is not null)
            {
                await actuals.RecordAsync(taskId, context, transaction, ct);
            }
        }

        if (changes is null)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await WriteReportAsync(transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            await writes.PatchAsync(snapshot.Id, snapshot.Key, changes, snapshot.Revision, false, null, WriteReportAsync, cancellationToken);
        }
        var added = written!;
        await events.PublishAsync(new CommentsChanged(snapshot.ProjectId, taskId));
        await SupersedeEarlierReportsAsync(taskId, added.Id, cancellationToken);
        var after = changes is null ? snapshot : await store.GetAsync(taskId, cancellationToken);

        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        var result = new ReportResult(
            projectKey, McpOpenUrls.WorkItem(issuer, projectKey, target.Key), target.Key, allStates.Single(s => s.Id == after.StateId).Name, added.Id, linksAdded, orphans, answers.Count, commitsAdded, [.. notAdded.Select(n => n.Entry)], queued);
        return PlanningReply.Of(result, $"Report for {target.Key} received; it is now {result.State}{QueuedCommitLine.Suffix(queued)}.");
    }

    // Parsed one commit at a time, before anything is written: reads only. A repository that is unreadable, or a string that does not parse, leaves the commit unresolved with its reason.
    private async Task<IReadOnlyList<ResolvedCommit>> ResolveCommitsAsync(IReadOnlyList<ReportCommit> commits, IReadOnlyList<DateTimeOffset?> times, CancellationToken cancellationToken)
    {
        var resolved = new List<ResolvedCommit>();
        for (var i = 0; i < commits.Count; i++)
        {
            var commit = commits[i];
            var sha = commit.Sha!.Trim();
            var url = string.IsNullOrWhiteSpace(commit.Url) ? null : commit.Url.Trim();
            try
            {
                var repo = string.IsNullOrWhiteSpace(commit.Repo)
                    ? (await repoAddresses.ParseCommitUrlAsync(url!, cancellationToken)).Repo
                    : await repoAddresses.ParseAsync(commit.Repo.Trim(), cancellationToken);
                resolved.Add(new ResolvedCommit(commit, sha, repo, url ?? repo.CommitUrl(sha), null, times[i]));
            }
            catch (ApiException e) when (e.Code is ApiErrorCodes.RepoUnreadable or ApiErrorCodes.Validation)
            {
                resolved.Add(new ResolvedCommit(commit, sha, null, url, e.Code, times[i]));
            }
        }
        return resolved;
    }

    // One AddAsync per repository. A repository that is unreadable, or a commit it does not have, keeps its commits as link cards; any other error fails the call.
    // A commit the code host would not read yet (rate limited) is queued, not a link card: the queue puts it on the task.
    private async Task<(int Added, IReadOnlyList<NotAdded> NotAdded, IReadOnlyList<QueuedCommitLine> Queued)> AddCommitsAsync(Guid taskId, IReadOnlyList<ResolvedCommit> resolved, CancellationToken cancellationToken)
    {
        var added = 0;
        var queued = new List<QueuedCommitLine>();
        var notAdded = resolved.Where(r => r.Repo is null).Select(r => new NotAdded(r, new CommitNotAdded(r.Sha, r.Input.Repo?.Trim() ?? r.Url ?? string.Empty, r.Reason!))).ToList();
        foreach (var group in resolved.Where(r => r.Repo is not null).GroupBy(r => r.Repo!))
        {
            try
            {
                var outcome = await taskCommits.AddAsync(taskId, [.. group.Select(r => new CommitRef(group.Key.WebUrl, r.Sha))], CommitSource.ReportTask, cancellationToken);
                added += group.Count() - outcome.Queued.Count;
                queued.AddRange(outcome.Queued.Select(QueuedCommitLine.Of));
            }
            catch (ApiException e) when (e.Code is ApiErrorCodes.RepoUnreadable or ApiErrorCodes.BadSha)
            {
                notAdded.AddRange(group.Select(r => new NotAdded(r, new CommitNotAdded(r.Sha, group.Key.Name, e.Code))));
            }
        }
        return (added, notAdded, queued);
    }

    // The pull request and each commit that was not added become a link titled by PlanMarkers; an address the task already has, or that this call repeats, is skipped.
    // A commit that has no address (an unparsed repository without a url) gets no card.
    // Saved without reading the address: up to 26 reads in one request would hold it for minutes. The cards' refresh reads them later.
    private async Task<int> AddLinksAsync(Guid taskId, IReadOnlyList<NotAdded> notAdded, string? prUrl, CancellationToken cancellationToken)
    {
        var existing = await linkCards.ListAsync(taskId, cancellationToken);
        var seen = existing.Code.Concat(existing.Pages).Select(l => l.Url).ToHashSet(StringComparer.Ordinal);
        var wanted = notAdded.Where(n => n.Commit.Url is not null).Select(n => (Url: n.Commit.Url!, Title: PlanMarkers.Commit(n.Commit.Sha, n.Commit.Input.Subject ?? string.Empty)))
            .Concat(prUrl is null ? [] : [(Url: prUrl.Trim(), Title: PlanMarkers.PullRequest(prUrl))]);

        var count = 0;
        foreach (var (url, title) in wanted)
        {
            if (seen.Add(url))
            {
                await linkCards.AddUrlAsync(taskId, url, title, null, AgentStamp.Of(agent), readPreview: false, cancellationToken: cancellationToken);
                count++;
            }
        }

        // The time of a commit that is a link: set on a new link and on one an earlier report made, and never over a time already there.
        foreach (var commit in notAdded.Where(n => n.Commit.Url is not null && n.Commit.CommittedAt is not null).Select(n => n.Commit))
        {
            await linkCards.SetCommitTimeAsync(taskId, commit.Url!, commit.CommittedAt!.Value, cancellationToken);
        }
        return count;
    }

    private sealed record ResolvedCommit(ReportCommit Input, string Sha, RepoRef? Repo, string? Url, string? Reason, DateTimeOffset? CommittedAt);

    private sealed record NotAdded(ResolvedCommit Commit, CommitNotAdded Entry);

    // One orphan task per left-undone item under the task's story, tagged with the task's wave, lane and model. An item the story
    // already has as a live orphan with that exact title is not made again.
    private async Task<IReadOnlyList<OrphanTask>> AddOrphansAsync(Guid projectId, PlanStory story, PlanTask task, IReadOnlyList<string> undone, CancellationToken cancellationToken)
    {
        var tags = PlanTags.Format(new PlanTaskTags(story.Wave, story.Lane, task.Tags.Model, Orphan: true));
        var missing = undone.Where(title => !story.Tasks.Any(t => t.Orphan && t.Title == title)).ToList();
        var created = missing.Count == 0
            ? null
            : await treeWriter.CreateTreeAsync(
                new WorkItemTreeCreate(
                    projectId,
                    story.Id,
                    [.. missing.Select(title => new WorkItemTreeCreate.Node(
                        WorkItemTypeId.Task,
                        title,
                        new WorkItemChanges { Tags = new FieldSet<IReadOnlyList<string>>(tags), Description = new FieldSet<string>($"Left undone by {task.Key}.") },
                        []))]),
                WriteOptions.User,
                cancellationToken);

        return
        [
            .. undone.Select(title => story.Tasks.FirstOrDefault(t => t.Orphan && t.Title == title) is { } existing
                ? new OrphanTask(existing.Key, existing.Title)
                : new OrphanTask(created!.Items[missing.IndexOf(title)].Key, title)),
        ];
    }

    // The newest report is the task's current one; the earlier live ones stay in the Log, marked superseded.
    private async Task SupersedeEarlierReportsAsync(Guid taskId, Guid newest, CancellationToken cancellationToken)
    {
        var earlier = (await comments.ListAsync(taskId, cancellationToken))
            .Where(c => c.Id != newest && c.Superseded is null && PlanMarkers.IsReport(c.Body));
        foreach (var comment in earlier)
        {
            await comments.SupersedeAsync(comment.Id, cancellationToken);
        }
    }

    // Done goes to the first Completed state (a task already Completed stays where it is). Blocked unassigns and returns to the first Proposed state. Partial stays, or starts (also reopens a Completed task).
    private static WorkItemChanges? StateMove(ReportStatus status, WorkItemSnapshot snapshot, IReadOnlyList<StateDto> allStates, StateCategory category)
    {
        var target = status switch
        {
            ReportStatus.Done => category == StateCategory.Completed ? null : WorkStates.First(allStates, snapshot.Type, StateCategory.Completed),
            ReportStatus.Blocked => WorkStates.First(allStates, snapshot.Type, StateCategory.Proposed),
            _ => category is StateCategory.Proposed or StateCategory.Completed ? WorkStates.First(allStates, snapshot.Type, StateCategory.InProgress) : null,
        };
        var changes = new WorkItemChanges
        {
            State = target is null || target.Id == snapshot.StateId ? null : new FieldSet<Guid>(target.Id),
            Assignee = status == ReportStatus.Blocked && snapshot.AssigneeId is not null ? new FieldSet<Guid?>(null) : null,
        };
        return changes is { State: null, Assignee: null } ? null : changes;
    }
}
