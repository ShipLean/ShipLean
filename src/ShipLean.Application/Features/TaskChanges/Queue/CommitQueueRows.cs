using Dapper;
using Npgsql;
using ShipLean.Contracts.TaskChanges;

namespace ShipLean.Application.Features.TaskChanges.Queue;

// Plain storage for work_item_commit_queue: no access check, no validation, no events. A claim leases rows with a token;
// every later write names it, so a worker that overran its lease changes nothing.
public sealed class CommitQueueRows(NpgsqlDataSource dataSource)
{
    public sealed record Claim(Guid Id, Guid LeaseToken, Guid WorkItemId, RepoRef Repo, string Sha, CommitSource Via, Guid AddedBy, string? AddedByAgent, int Attempts, DateTimeOffset QueuedAt);

    public sealed record Depth(int Waiting, DateTimeOffset? OldestQueuedAt);

    private sealed record ClaimRow(Guid Id, Guid LeaseToken, Guid WorkItemId, string Provider, string Host, string Path, string Sha, string AddedVia, Guid AddedBy, string? AddedByAgent, int Attempts, DateTime QueuedAt);

    private sealed record WaitingRow(string Provider, string Host, string Path, string Sha, DateTime NextAttemptAt);

    private sealed record DepthRow(int Waiting, DateTime? Oldest);

    // Queues the commits for the item, due at their TryAt. A commit already waiting for the item is left as it is.
    public async Task EnqueueAsync(Guid workItemId, IReadOnlyList<QueuedCommit> commits, CommitSource via, Guid addedBy, string? addedByAgent, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        foreach (var commit in commits)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO work_item_commit_queue (id, work_item_id, provider, host, path, sha, added_via, added_by, added_by_agent, next_attempt_at)
                VALUES (@id, @workItemId, @provider, @host, @path, @sha, @via, @addedBy, @addedByAgent, @next)
                ON CONFLICT (work_item_id, provider, host, path, sha) WHERE resolved_at IS NULL DO NOTHING
                """,
                new
                {
                    id = Guid.NewGuid(),
                    workItemId,
                    provider = ProviderText(commit.Repo.Provider),
                    host = commit.Repo.Host,
                    path = commit.Repo.Path,
                    sha = commit.Sha,
                    via = ViaText(via),
                    addedBy,
                    addedByAgent,
                    next = commit.TryAt.ToUniversalTime(),
                },
                cancellationToken: cancellationToken));
        }
    }

    public async Task<IReadOnlyList<QueuedCommit>> ListWaitingAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WaitingRow>(new CommandDefinition(
            """
            SELECT provider, host, path, sha, next_attempt_at AS NextAttemptAt
            FROM work_item_commit_queue
            WHERE work_item_id = @workItemId AND resolved_at IS NULL
            ORDER BY queued_at, id
            """,
            new { workItemId }, cancellationToken: cancellationToken));
        return [.. rows.Select(r => new QueuedCommit(RepoOf(r.Provider, r.Host, r.Path), r.Sha, Utc(r.NextAttemptAt)))];
    }

    // Leases up to limit due rows (not on a paused host) until now + lease, oldest due first, and counts the try.
    public async Task<IReadOnlyList<Claim>> ClaimAsync(DateTimeOffset now, IReadOnlyList<string> pausedHosts, int limit, TimeSpan lease, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ClaimRow>(new CommandDefinition(
            """
            UPDATE work_item_commit_queue q
            SET leased_until = @until, lease_token = @token, attempts = q.attempts + 1
            WHERE q.id IN (
                SELECT id FROM work_item_commit_queue
                WHERE resolved_at IS NULL AND next_attempt_at <= @now AND (leased_until IS NULL OR leased_until <= @now)
                  AND NOT (host = ANY(@paused))
                ORDER BY next_attempt_at, queued_at, id
                LIMIT @limit
                FOR UPDATE SKIP LOCKED)
            RETURNING q.id, q.lease_token AS LeaseToken, q.work_item_id AS WorkItemId, q.provider, q.host, q.path, q.sha,
                      q.added_via AS AddedVia, q.added_by AS AddedBy, q.added_by_agent AS AddedByAgent, q.attempts, q.queued_at AS QueuedAt
            """,
            new { now = now.ToUniversalTime(), until = (now + lease).ToUniversalTime(), token = Guid.NewGuid(), paused = pausedHosts.ToArray(), limit },
            cancellationToken: cancellationToken));
        return [.. rows
            .OrderBy(r => r.WorkItemId)
            .Select(r => new Claim(r.Id, r.LeaseToken, r.WorkItemId, RepoOf(r.Provider, r.Host, r.Path), r.Sha, ViaOf(r.AddedVia), r.AddedBy, r.AddedByAgent, r.Attempts, Utc(r.QueuedAt)))];
    }

    // Finished: result is added, skipped, missing or unreadable.
    public async Task<bool> ResolveAsync(Claim claim, string result, string? error, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE work_item_commit_queue SET resolved_at = @now, result = @result, last_error = @error, leased_until = NULL
            WHERE id = @Id AND lease_token = @LeaseToken AND resolved_at IS NULL
            """,
            new { claim.Id, claim.LeaseToken, result, error, now = now.ToUniversalTime() },
            cancellationToken: cancellationToken)) == 1;
    }

    // Not done yet: due again at next. A rate limit does not count as a try (countsAsTry false gives the claim's try back).
    public async Task<bool> BackOffAsync(Claim claim, DateTimeOffset next, string error, bool countsAsTry, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE work_item_commit_queue
            SET next_attempt_at = @next, last_error = @error, leased_until = NULL, attempts = CASE WHEN @countsAsTry THEN attempts ELSE attempts - 1 END
            WHERE id = @Id AND lease_token = @LeaseToken AND resolved_at IS NULL
            """,
            new { claim.Id, claim.LeaseToken, next = next.ToUniversalTime(), error, countsAsTry },
            cancellationToken: cancellationToken)) == 1;
    }

    // How many commits wait, and since when the oldest has.
    public async Task<Depth> DepthAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<DepthRow>(new CommandDefinition(
            "SELECT count(*)::int AS Waiting, min(queued_at) AS Oldest FROM work_item_commit_queue WHERE resolved_at IS NULL",
            cancellationToken: cancellationToken));
        return new Depth(row.Waiting, row.Oldest is { } oldest ? Utc(oldest) : null);
    }

    private static RepoRef RepoOf(string provider, string host, string path)
        => new(provider == "gitlab" ? CodeProvider.Gitlab : CodeProvider.Github, host, path);

    private static string ProviderText(CodeProvider provider) => provider == CodeProvider.Gitlab ? "gitlab" : "github";

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static string ViaText(CommitSource source) => source switch
    {
        CommitSource.ReportTask => "report_task",
        CommitSource.AddCommits => "add_commits",
        CommitSource.Form => "form",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "A migration never queues a commit."),
    };

    private static CommitSource ViaOf(string text) => text switch
    {
        "report_task" => CommitSource.ReportTask,
        "form" => CommitSource.Form,
        _ => CommitSource.AddCommits,
    };
}
