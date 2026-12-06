using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShipLean.Application.Features.TaskChanges.Commits;
using ShipLean.Contracts;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.TaskChanges.Queue;

// Works through work_item_commit_queue (SHIP-2460): reads each due commit from its code host and puts it on its item, as the
// call that queued it would have. A host that answers with a rate limit is paused (CodeHostPause) until it said, and its rows
// wait without using up a try. A commit the host does not have, or a repository it won't let ShipLean read after MaxAttempts
// tries, is given up with one ShipLean comment on the item, written as the person who sent it: the call that sent it has
// already answered, so the item is where they find out. Tests drive RunDueAsync with their own clock; CommitQueueService is
// the hosted loop.
public sealed class CommitQueueWorker(
    CommitQueueRows queue, CodeHostPause pause, IServiceScopeFactory scopes, IUsageEvents usage, TimeProvider clock, ILogger<CommitQueueWorker> logger)
{
    public const int MaxAttempts = 6;
    public const int BatchSize = 25;
    public const string AgentName = "ShipLean";
    public const string Webhook = "commit queue";

    // Longer than BatchSize reads take.
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    // A queue whose oldest commit has waited this long is logged as a warning, not information.
    public static readonly TimeSpan Stalled = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan[] Backoff = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    // The wait after an unreadable try, given the tries made so far; null when the commit has had its last try.
    public static TimeSpan? RetryAfter(int attempts)
        => attempts >= MaxAttempts ? null : Backoff[Math.Clamp(attempts, 1, Backoff.Length) - 1];

    // Works every commit due now, batch by batch. Answers how many it tried.
    public async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var tried = 0;
        while (true)
        {
            var now = clock.GetUtcNow();
            var claims = await queue.ClaimAsync(now, pause.Paused(now), BatchSize, Lease, cancellationToken);
            if (claims.Count == 0)
            {
                break;
            }

            await WorkAsync(claims, cancellationToken);
            tried += claims.Count;
        }

        if (tried > 0)
        {
            await LogDepthAsync(cancellationToken);
        }

        return tried;
    }

    private async Task WorkAsync(IReadOnlyList<CommitQueueRows.Claim> claims, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var host = services.GetRequiredService<ICodeHost>();
        var rows = services.GetRequiredService<TaskCommitRows>();
        var added = new Dictionary<Guid, List<Guid>>();
        var touched = new HashSet<Guid>();
        var resolved = new List<(CommitQueueRows.Claim Claim, string Result)>();
        foreach (var claim in claims)
        {
            touched.Add(claim.WorkItemId);
            var now = clock.GetUtcNow();
            if (pause.Until(claim.Repo.Host, now) is { } until)
            {
                await queue.BackOffAsync(claim, until, "rate limited", countsAsTry: false, cancellationToken);
                continue;
            }

            var read = await host.ReadCommitAsync(claim.Repo, claim.Sha, cancellationToken);
            switch (read.Status)
            {
                case CommitReadStatus.Found:
                    var inserted = await rows.InsertAsync(claim.WorkItemId, [(claim.Repo, read.Meta!)], claim.Via, claim.AddedBy, claim.AddedByAgent, cancellationToken);
                    var result = inserted.Count > 0 ? "added" : "skipped";
                    if (await queue.ResolveAsync(claim, result, null, now, cancellationToken))
                    {
                        resolved.Add((claim, result));
                    }

                    if (inserted.Count > 0)
                    {
                        if (!added.TryGetValue(claim.WorkItemId, out var ids))
                        {
                            ids = [];
                            added[claim.WorkItemId] = ids;
                        }

                        ids.AddRange(inserted);
                    }
                    break;
                case CommitReadStatus.Unreadable when read.HttpStatus == 429:
                    var resume = pause.Pause(claim.Repo.Host, read.RetryIn, now);
                    logger.LogInformation("Commit queue: {Host} is limiting ShipLean's requests; waiting until {Until:O}", claim.Repo.Host, resume);
                    await queue.BackOffAsync(claim, resume, "rate limited", countsAsTry: false, cancellationToken);
                    break;
                case CommitReadStatus.Missing:
                    if (await GiveUpAsync(services, claim, "missing", $"{claim.Repo.Name} has no commit {claim.Sha}", now, cancellationToken))
                    {
                        resolved.Add((claim, "missing"));
                    }
                    break;
                default:
                    if (RetryAfter(claim.Attempts) is { } wait)
                    {
                        await queue.BackOffAsync(claim, now + wait, $"unreadable ({read.HttpStatus})", countsAsTry: true, cancellationToken);
                    }
                    else if (await GiveUpAsync(services, claim, "unreadable", $"ShipLean can't read {claim.Repo.Name} (HTTP {read.HttpStatus}); check that it can reach {claim.Repo.Host} and the instance token can see the repository", now, cancellationToken))
                    {
                        resolved.Add((claim, "unreadable"));
                    }
                    break;
            }
        }

        foreach (var workItemId in touched)
        {
            var projectId = await AnnounceAsync(services, rows, workItemId, added.GetValueOrDefault(workItemId) ?? [], cancellationToken);
            foreach (var (claim, result) in resolved.Where(r => r.Claim.WorkItemId == workItemId))
            {
                Track(projectId, claim, result);
            }
        }
    }

    private void Track(Guid? projectId, CommitQueueRows.Claim claim, string result)
    {
        var now = clock.GetUtcNow();
        usage.Track(new UsageEvent(
            UsageEventNames.TaskCommitsQueueResolved, UsageSurface.System, UsageActor.System, projectId, projectId is null ? 0 : 1, UsageOutcome.Ok, null, null,
            $"system:{nameof(CommitQueueWorker)}", now,
            new Dictionary<string, object> { [UsageProps.Reason] = result, [UsageProps.WaitSeconds] = (long)Math.Max(0, (now - claim.QueuedAt).TotalSeconds) }));
    }

    // What AddAsync does after a call that added something: one commits revision, the outdated marks; and the event for any item
    // whose queue changed, so its Changes section shows the commits that left it.
    // Answers the item's project, or null when the item is gone.
    private static async Task<Guid?> AnnounceAsync(IServiceProvider services, TaskCommitRows rows, Guid workItemId, List<Guid> inserted, CancellationToken cancellationToken)
    {
        var item = await rows.FindItemAsync(workItemId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        if (inserted.Count > 0)
        {
            var all = await rows.ListAsync(workItemId, cancellationToken);
            var added = all.Where(c => inserted.Contains(c.Id)).ToList();
            await services.GetRequiredService<IRevisionNotes>().AddAsync(workItemId, FieldIds.Commits, TaskCommits.Label(added), WriteOptions.FromWebhook(Webhook), cancellationToken);
            await services.GetRequiredService<ICodeComments>().MarkOutdatedAsync(workItemId, added, cancellationToken);
        }

        await services.GetRequiredService<IProjectEvents>().PublishAsync(new CommitsChanged(item.ProjectId, workItemId));
        return item.ProjectId;
    }

    // False when another worker took the row over (nothing written).
    private async Task<bool> GiveUpAsync(IServiceProvider services, CommitQueueRows.Claim claim, string result, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await queue.ResolveAsync(claim, result, reason, now, cancellationToken))
        {
            return false;
        }

        var text = $"ShipLean could not add commit {claim.Sha} to this item: {reason}. It was sent with {Via(claim.Via)} while {claim.Repo.Host} was limiting ShipLean's requests, "
                   + "so it waited in the commit queue. Send it again with the right repository and sha.";
        await services.GetRequiredService<ICommentStore>().AddAsAgentAsync(claim.WorkItemId, new CommentCreate(text), AgentName, claim.AddedBy, cancellationToken);
        logger.LogWarning("Commit queue gave up on {Repo}@{Sha} for work item {WorkItemId}: {Result}", claim.Repo.Name, claim.Sha, claim.WorkItemId, result);
        return true;
    }

    private async Task LogDepthAsync(CancellationToken cancellationToken)
    {
        var depth = await queue.DepthAsync(cancellationToken);
        var age = depth.OldestQueuedAt is { } oldest ? clock.GetUtcNow() - oldest : TimeSpan.Zero;
        var level = age >= Stalled ? LogLevel.Warning : LogLevel.Information;
        logger.Log(level, "Commit queue: {Waiting} commits waiting, the oldest for {OldestMinutes:F0} minutes", depth.Waiting, age.TotalMinutes);
    }

    private static string Via(CommitSource via) => via switch
    {
        CommitSource.ReportTask => "report_task",
        CommitSource.Form => "the Changes form",
        _ => "add_commits",
    };
}
