using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// The design_system table: one row per project. Claims are leases, so two hosts never read the same project at once.
public sealed class DesignSystemRows(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Columns =
        "project_id AS projectId, repo_url AS repoUrl, branch, status, problem, problem_sha AS problemSha, head_sha AS headSha, sha, committed_at AS committedAt, read_at AS readAt, reading::text AS reading, rules_version AS rulesVersion, next_read_at AS nextReadAt, lease_until AS leaseUntil";

    private const string GetSql = $"SELECT {Columns} FROM design_system WHERE project_id = @projectId";

    private const string SaveSql =
        """
        INSERT INTO design_system (project_id, repo_url, branch, status, problem, problem_sha, head_sha, sha, committed_at, read_at, reading, rules_version, next_read_at, lease_until)
        VALUES (@projectId, @repoUrl, @branch, @status, @problem, @problemSha, @headSha, @sha, @committedAt, @readAt, @reading::jsonb, @rulesVersion, @nextReadAt, @leaseUntil)
        ON CONFLICT (project_id) DO UPDATE SET
            repo_url = EXCLUDED.repo_url, branch = EXCLUDED.branch, status = EXCLUDED.status, problem = EXCLUDED.problem, problem_sha = EXCLUDED.problem_sha,
            head_sha = EXCLUDED.head_sha, sha = EXCLUDED.sha, committed_at = EXCLUDED.committed_at, read_at = EXCLUDED.read_at, reading = EXCLUDED.reading,
            rules_version = EXCLUDED.rules_version, next_read_at = EXCLUDED.next_read_at, lease_until = EXCLUDED.lease_until
        """;

    // Projects with Design on and a repository set that have no row, a row for another repository or branch, or a due row without a live lease.
    // The project rows are locked first, so a second caller skips them; the upsert's own lease test settles a claim that raced a commit.
    private const string ClaimDueSql =
        """
        WITH due AS (
            SELECT p.id, p.repo_url, COALESCE(NULLIF(btrim(p.repo_base_branch), ''), 'main') AS branch
            FROM project p
            LEFT JOIN design_system d ON d.project_id = p.id
            WHERE p.design_enabled AND COALESCE(p.repo_url, '') <> ''
              AND (d.project_id IS NULL
                   OR ((d.repo_url <> p.repo_url OR d.branch <> COALESCE(NULLIF(btrim(p.repo_base_branch), ''), 'main')
                        OR d.next_read_at IS NULL OR d.next_read_at <= @now)
                       AND (d.lease_until IS NULL OR d.lease_until <= @now)))
            ORDER BY d.next_read_at NULLS FIRST, p.id
            LIMIT @batch
            FOR UPDATE OF p SKIP LOCKED)
        INSERT INTO design_system AS t (project_id, repo_url, branch, status, lease_until)
        SELECT id, repo_url, branch, 'unreadable', @leaseUntil FROM due
        ON CONFLICT (project_id) DO UPDATE SET lease_until = @leaseUntil
            WHERE t.lease_until IS NULL OR t.lease_until <= @now
        RETURNING project_id
        """;

    private const string TryClaimSql =
        """
        INSERT INTO design_system AS t (project_id, repo_url, branch, status, lease_until)
        SELECT p.id, p.repo_url, COALESCE(NULLIF(btrim(p.repo_base_branch), ''), 'main'), 'unreadable', @leaseUntil
        FROM project p WHERE p.id = @projectId AND p.design_enabled AND COALESCE(p.repo_url, '') <> ''
        ON CONFLICT (project_id) DO UPDATE SET lease_until = @leaseUntil
            WHERE t.lease_until IS NULL OR t.lease_until <= @now
        RETURNING project_id
        """;

    public async Task<DesignSystemRow?> GetAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var stored = await connection.QuerySingleOrDefaultAsync<StoredRow>(new CommandDefinition(GetSql, new { projectId }, cancellationToken: cancellationToken));
        return stored is null ? null : ToRow(stored);
    }

    public async Task SaveAsync(DesignSystemRow row, CancellationToken cancellationToken = default)
    {
        if (row.Status is DesignSystemStatus.NoRepository or DesignSystemStatus.NotRead)
        {
            throw new ArgumentException($"{row.Status} is an answer, not a stored status.", nameof(row));
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(SaveSql, new
        {
            projectId = row.ProjectId, repoUrl = row.RepoUrl, branch = row.Branch, status = StatusName(row.Status), problem = row.Problem, problemSha = row.ProblemSha,
            headSha = row.HeadSha, sha = row.Sha, committedAt = row.CommittedAt?.ToUniversalTime(), readAt = row.ReadAt?.ToUniversalTime(),
            reading = row.Reading is null ? null : JsonSerializer.Serialize(row.Reading, Json), rulesVersion = row.RulesVersion,
            nextReadAt = row.NextReadAt?.ToUniversalTime(), leaseUntil = row.LeaseUntil?.ToUniversalTime(),
        }, cancellationToken: cancellationToken));
    }

    // Leases up to batch projects until now + lease, and answers their ids.
    public async Task<IReadOnlyList<Guid>> ClaimDueAsync(DateTimeOffset now, TimeSpan lease, int batch, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            ClaimDueSql, new { now = now.ToUniversalTime(), leaseUntil = (now + lease).ToUniversalTime(), batch }, cancellationToken: cancellationToken));
        return [.. ids];
    }

    // Leases one project, due or not. False when another reader holds the lease, or the project has Design off or no repository.
    public async Task<bool> TryClaimAsync(Guid projectId, DateTimeOffset now, TimeSpan lease, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var claimed = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            TryClaimSql, new { projectId, now = now.ToUniversalTime(), leaseUntil = (now + lease).ToUniversalTime() }, cancellationToken: cancellationToken));
        return claimed is not null;
    }

    private static string StatusName(DesignSystemStatus status) => JsonNamingPolicy.CamelCase.ConvertName(status.ToString());

    private static DesignSystemRow ToRow(StoredRow r) => new(
        r.ProjectId, r.RepoUrl, r.Branch, Enum.Parse<DesignSystemStatus>(r.Status, ignoreCase: true), r.Problem, r.ProblemSha, r.HeadSha, r.Sha,
        Utc(r.CommittedAt), Utc(r.ReadAt), r.Reading is null ? null : JsonSerializer.Deserialize<DesignReading>(r.Reading, Json), r.RulesVersion,
        Utc(r.NextReadAt), Utc(r.LeaseUntil));

    private static DateTimeOffset? Utc(DateTime? value) => value is null ? null : new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc));

    private sealed record StoredRow(
        Guid ProjectId, string RepoUrl, string Branch, string Status, string? Problem, string? ProblemSha, string? HeadSha, string? Sha,
        DateTime? CommittedAt, DateTime? ReadAt, string? Reading, int? RulesVersion, DateTime? NextReadAt, DateTime? LeaseUntil);
}
