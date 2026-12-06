using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using ShipLean.Application.Features.TaskChanges.Queue;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.TaskChanges.Commits;

// ITaskCommits over TaskCommitRows. Every commit is validated and read from the host before anything is written; the writes
// are one transaction. The revision, the event and the outdated marks come after the commit, and only for a call that added something.
// A commit on a host that is limiting ShipLean's requests (CodeHostPause, or a 429 during this call) is not read: it is queued
// (CommitQueueRows) after the reads all succeed, and CommitQueueWorker adds it later.
public sealed partial class TaskCommits(
    TaskCommitRows rows, CommitQueueRows queue, CodeHostPause pause, TimeProvider clock, IRepoAddresses addresses, ICodeHost host, IRevisionNotes notes,
    ICodeComments comments, IProjectEvents events, ICurrentUser currentUser, ICurrentAgent currentAgent, IUsageEvents usage, ILogger<TaskCommits> logger) : ITaskCommits
{
    private const int MaxCommits = 25;

    public async Task<AddCommitsOutcome> AddAsync(Guid workItemId, IReadOnlyList<CommitRef> commits, CommitSource via, CancellationToken cancellationToken = default)
    {
        if (commits.Count > MaxCommits)
        {
            throw ApiException.Validation($"Send at most {MaxCommits} commits at a time.", "commits");
        }

        var item = await rows.FindItemAsync(workItemId, cancellationToken) ?? throw ApiException.NotFound("That work item does not exist.");
        if (item.Type is not ("task" or "bug"))
        {
            throw ApiException.NotTaskOrBug(await NotTaskOrBugMessageAsync(workItemId, item.Type, cancellationToken));
        }

        var (read, queued) = await ReadAllAsync(commits, via, cancellationToken);
        var alreadyThere = new List<TaskCommit>();
        if (queued.Count > 0)
        {
            // A commit the item already has is skipped, as a read one would be, rather than queued.
            var existing = await rows.ListAsync(workItemId, cancellationToken);
            alreadyThere = [.. existing.Where(c => queued.Any(q => IsSame(q, c)))];
            queued = [.. queued.Where(q => !existing.Any(c => IsSame(q, c)))];
        }

        if (queued.Count > 0)
        {
            await queue.EnqueueAsync(workItemId, queued, via, currentUser.Id, AgentStamp.Of(currentAgent), cancellationToken);
            usage.Track(new UsageEvent(
                UsageEventNames.TaskCommitsQueued, UsageSurface.System, UsageActor.System, item.ProjectId, 1, UsageOutcome.Ok, null, null,
                $"system:{nameof(TaskCommits)}", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Count] = queued.Count }));
            logger.LogInformation("Commit queue: queued {Queued} commits for work item {WorkItemId} from {Via}; the code host is limiting ShipLean's requests", queued.Count, workItemId, via);
            await events.PublishAsync(new CommitsChanged(item.ProjectId, workItemId));
        }

        if (read.Count == 0)
        {
            return new AddCommitsOutcome([], alreadyThere, queued);
        }

        // A migration runs in a startup job with no request, so there is no user to read.
        Guid? addedBy = via == CommitSource.Migration ? null : currentUser.Id;
        var inserted = await rows.InsertAsync(workItemId, read, via, addedBy, AgentStamp.Of(currentAgent), cancellationToken);
        var all = await rows.ListAsync(workItemId, cancellationToken);
        var wanted = read.Select(r => (r.Repo.Path, r.Meta.Sha)).ToHashSet();
        var added = all.Where(c => inserted.Contains(c.Id)).ToList();
        var skipped = all.Where(c => !inserted.Contains(c.Id) && wanted.Contains((c.Repo.Path, c.Sha))).ToList();

        if (via != CommitSource.Migration && added.Count > 0)
        {
            await notes.AddAsync(workItemId, FieldIds.Commits, Label(added), WriteOptions.User, cancellationToken);
            await events.PublishAsync(new CommitsChanged(item.ProjectId, workItemId));
            await comments.MarkOutdatedAsync(workItemId, added, cancellationToken);
        }

        return new AddCommitsOutcome(added, [.. skipped, .. alreadyThere.Where(a => !skipped.Any(s => s.Id == a.Id))], queued);
    }

    public Task<IReadOnlyList<TaskCommit>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default) => rows.ListAsync(workItemId, cancellationToken);

    public Task<IReadOnlyList<QueuedCommit>> ListQueuedAsync(Guid workItemId, CancellationToken cancellationToken = default) => queue.ListWaitingAsync(workItemId, cancellationToken);

    // The commits read, and the ones to queue because their host is limiting ShipLean. Every sha and repository is still checked
    // (a malformed one fails the call), and a commit on a host that has not limited us is still read, so a missing commit or an
    // unreadable repository still fails the whole call. A migration ignores the pause and throws rate_limited instead.
    private async Task<(List<(RepoRef Repo, CommitMeta Meta)> Read, List<QueuedCommit> Queued)> ReadAllAsync(
        IReadOnlyList<CommitRef> commits, CommitSource via, CancellationToken cancellationToken)
    {
        var canQueue = via != CommitSource.Migration;
        var read = new List<(RepoRef Repo, CommitMeta Meta)>();
        var queued = new List<QueuedCommit>();
        var parsed = new Dictionary<string, RepoRef>(StringComparer.Ordinal);
        foreach (var commit in commits)
        {
            var sha = commit.Sha?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!ShaPattern().IsMatch(sha))
            {
                throw ApiException.BadSha("A commit sha is 7 to 64 hex characters.");
            }

            if (!parsed.TryGetValue(commit.Repo, out var repo))
            {
                repo = await addresses.ParseAsync(commit.Repo, cancellationToken);
                parsed[commit.Repo] = repo;
            }

            if (canQueue && pause.Until(repo.Host, clock.GetUtcNow()) is { } until)
            {
                Queue(queued, repo, sha, until);
                continue;
            }

            var result = await host.ReadCommitAsync(repo, sha, cancellationToken);
            switch (result.Status)
            {
                case CommitReadStatus.Unreadable when result.HttpStatus == 429 && canQueue:
                    Queue(queued, repo, sha, pause.Pause(repo.Host, result.RetryIn, clock.GetUtcNow()));
                    continue;
                case CommitReadStatus.Unreadable when result.HttpStatus == 429:
                    throw ApiException.RateLimited($"{repo.Host} is limiting ShipLean's requests. Try again in a few minutes.");
                case CommitReadStatus.Unreadable:
                    throw ApiException.RepoUnreadable($"ShipLean can't read {repo.Name}. Check that ShipLean can reach {repo.Host} and the instance token can see it.", result.HttpStatus);
                case CommitReadStatus.Missing:
                    throw ApiException.BadSha($"{repo.Name} has no commit {sha}.");
            }

            var meta = result.Meta!;
            if (!read.Any(r => r.Repo.Path == repo.Path && r.Meta.Sha == meta.Sha))
            {
                read.Add((repo, meta));
            }
        }

        return (read, queued);
    }

    private static bool IsSame(QueuedCommit queued, TaskCommit commit)
        => commit.Repo.Host == queued.Repo.Host && commit.Repo.Path == queued.Repo.Path && commit.Sha.StartsWith(queued.Sha, StringComparison.Ordinal);

    private static void Queue(List<QueuedCommit> queued, RepoRef repo, string sha, DateTimeOffset tryAt)
    {
        if (!queued.Any(q => q.Repo.Path == repo.Path && q.Repo.Host == repo.Host && q.Sha == sha))
        {
            queued.Add(new QueuedCommit(repo, sha, tryAt));
        }
    }

    private async Task<string> NotTaskOrBugMessageAsync(Guid workItemId, string type, CancellationToken cancellationToken)
    {
        var keys = type == "story" ? await rows.ChildKeysAsync(workItemId, cancellationToken) : [];
        return keys.Count > 0
            ? $"Commits go on a Task or Bug, not a {type}. Add them to one of its tasks: {string.Join(", ", keys)}."
            : $"Commits go on a Task or Bug, not a {type}.";
    }

    public static string Label(IReadOnlyList<TaskCommit> added)
        => $"Commits +{added.Count} ({string.Join(", ", added.Select(c => c.Repo.Name).Distinct())})";

    [GeneratedRegex("^[0-9a-f]{7,64}$")]
    private static partial Regex ShaPattern();
}
