using System.Text;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.TaskChanges;

namespace ShipLean.Application.Features.Design;

// Reads one project's repository and saves the design_system row. The caller holds the lease (ReadAsync takes it; the worker
// claimed it): this releases it on every path. Reads go by the head's sha, so one reading is one commit. Logs the repository and
// the status, never contents.
public sealed class DesignReader(
    NpgsqlDataSource dataSource, DesignSystemRows rows, IServiceScopeFactory scopes, IDesignEngine engine, DesignHostPause pause,
    TimeProvider clock, ILogger<DesignReader> logger) : IDesignReader
{
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    // How long an unreadable repository waits. A rate limit waits what the host said, or DesignHostPause.DefaultWait.
    public static readonly TimeSpan UnreadableWait = TimeSpan.FromHours(1);
    
    private const string ProjectSql = "SELECT design_enabled AS enabled, repo_url AS repoUrl, repo_base_branch AS branch FROM project WHERE id = @projectId";

    private static readonly string[] LogoKeys = ["mark", "mark-dark", "lockup-light", "lockup-dark", "mono", "favicon"];
    private static readonly string[] AgentFiles = ["AGENTS.md", "CLAUDE.md"];

    // Reads now, when no other reader holds the project.
    public async Task ReadAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (await rows.TryClaimAsync(projectId, clock.GetUtcNow(), Lease, cancellationToken))
        {
            await ReadClaimedAsync(projectId, cancellationToken);
        }
    }

    // For a project whose lease the caller took. Never throws for a host failure; always lets the lease go.
    public async Task ReadClaimedAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var saved = false;
        try
        {
            saved = await ReadOnceAsync(projectId, cancellationToken);
        }
        finally
        {
            if (!saved)
            {
                await ReleaseAsync(projectId);
            }
        }
    }

    // True when a row was saved (which ends the lease).
    private async Task<bool> ReadOnceAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var project = await LoadProjectAsync(projectId, cancellationToken);
        if (project is not { Enabled: true } || string.IsNullOrWhiteSpace(project.RepoUrl))
        {
            return false;
        }

        var branch = DesignBranch.From(project.Branch);
        var stored = await rows.GetAsync(projectId, cancellationToken);
        var current = stored is not null && stored.RepoUrl == project.RepoUrl && DesignBranch.From(stored.Branch) == branch ? stored : null;
        var now = clock.GetUtcNow();
        var basis = current is null ? Fresh(projectId, project.RepoUrl, branch) : current with { Branch = branch };

        await using var scope = scopes.CreateAsyncScope();
        RepoRef repo;
        try
        {
            repo = await scope.ServiceProvider.GetRequiredService<IRepoAddresses>().ParseAsync(project.RepoUrl, cancellationToken);
        }
        catch (ApiException refused) when (refused.Code is ApiErrorCodes.RepoUnreadable or ApiErrorCodes.Validation)
        {
            logger.LogInformation(refused, "Design: the address of project {ProjectId} was refused ({Code})", projectId, refused.Code);
            return await SaveUnreadableAsync(basis, now, cancellationToken);
        }

        if (pause.Until(repo.Host, now) is { } until)
        {
            return await SaveWaitingAsync(basis, until, cancellationToken);
        }

        var host = scope.ServiceProvider.GetRequiredService<ICodeHost>();
        var head = await host.ReadHeadAsync(repo, branch, cancellationToken);
        if (head.Status != CommitReadStatus.Found || head.Sha is null)
        {
            return await SaveFailureAsync(repo, basis, head.Status, head.HttpStatus, head.RetryIn, cancellationToken);
        }

        if (current is { Status: not DesignSystemStatus.Unreadable, ReadAt: not null } && current.HeadSha == head.Sha && current.RulesVersion == DesignRules.Version)
        {
            return await SaveAsync(current with { ReadAt = now, NextReadAt = now + DesignRules.ReadEvery, LeaseUntil = null }, cancellationToken);
        }

        var tree = await host.ReadTreeAsync(repo, head.Sha, cancellationToken);
        if (tree.Status != CommitReadStatus.Found)
        {
            return await SaveFailureAsync(repo, basis, tree.Status, tree.HttpStatus, tree.RetryIn, cancellationToken);
        }

        var paths = new HashSet<string>(tree.Paths, StringComparer.Ordinal);
        var ground = new Ground(repo, host, head.Sha, paths, tree.Truncated);
        var outcome = await ReadSystemAsync(ground, cancellationToken);
        logger.LogInformation("Design: read {Repo} at {Sha}: {Outcome}", repo.Name, head.Sha[..8], outcome.Kind);
        return outcome.Kind switch
        {
            Kind.Unreadable => await SaveUnreadableAsync(basis, now, cancellationToken),
            Kind.RateLimited => await SaveRateLimitedAsync(repo, basis, outcome.RetryIn, cancellationToken),
            Kind.NoManifest => await SaveAsync(Verdict(basis, DesignSystemStatus.NoManifest, head, now) with { Reading = null, Sha = null, CommittedAt = null }, cancellationToken),
            Kind.Problem => await SaveAsync(
                Verdict(basis, basis.Reading is null ? DesignSystemStatus.Broken : DesignSystemStatus.Stale, head, now) with { Problem = outcome.Problem, ProblemSha = head.Sha },
                cancellationToken),
            _ => await SaveAsync(
                Verdict(basis, DesignSystemStatus.Ok, head, now) with { Sha = head.Sha, CommittedAt = head.CommittedAt, Reading = outcome.Reading },
                cancellationToken),
        };
    }

    private async Task<Outcome> ReadSystemAsync(Ground ground, CancellationToken cancellationToken)
    {
        if (!ground.Has(DesignRules.ManifestPath) && !ground.Truncated)
        {
            return new Outcome(Kind.NoManifest);
        }

        var manifestRead = await ground.ReadAsync(DesignRules.ManifestPath, cancellationToken);
        if (manifestRead.Status == CommitReadStatus.Unreadable)
        {
            return Unreadable(manifestRead);
        }

        if (manifestRead.Status == CommitReadStatus.Missing)
        {
            return new Outcome(Kind.NoManifest);
        }

        if (TooBig(manifestRead.Text, DesignRules.MaxTextBytes))
        {
            return Fail($"is larger than {DesignRules.MaxTextBytes / 1024} KB");
        }

        var parsed = engine.ParseManifest(manifestRead.Text!);
        if (parsed.Manifest is not { } manifest)
        {
            return Fail(parsed.Problem ?? "can’t be read");
        }

        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var tokens = await ground.ReadAsync(manifest.Tokens, cancellationToken);
        switch (tokens.Status)
        {
            case CommitReadStatus.Unreadable:
                return Unreadable(tokens);
            case CommitReadStatus.Missing:
                return Fail($"names a tokens file that isn’t there: {manifest.Tokens}");
        }

        if (TooBig(tokens.Text, DesignRules.MaxTextBytes))
        {
            return Fail($"names a tokens file that is larger than {DesignRules.MaxTextBytes / 1024} KB: {manifest.Tokens}");
        }

        texts[manifest.Tokens] = tokens.Text!;
        var optional = new List<(string Path, int Max)> { (DesignRules.ReadmePath, DesignRules.MaxTextBytes) };
        optional.AddRange(AgentFiles.Select(file => (file, DesignRules.MaxTextBytes)));
        optional.AddRange(LogoKeys.Where(manifest.Logo.ContainsKey).Select(key => (manifest.Logo[key], DesignRules.MaxLogoBytes)));
        foreach (var (path, max) in optional.Where(file => !texts.ContainsKey(file.Path)))
        {
            var read = await ground.ReadAsync(path, cancellationToken);
            if (read.Status == CommitReadStatus.Unreadable)
            {
                return Unreadable(read);
            }

            if (read.Status == CommitReadStatus.Found && !TooBig(read.Text, max))
            {
                texts[path] = read.Text!;
            }
        }

        return new Outcome(Kind.Ok, Reading: engine.Rate(manifest, new DesignFiles(ground.Paths, ground.Truncated, texts)));
    }

    // A file the host would not give: a rate limit is not an unreadable repository.
    private static Outcome Unreadable(FileRead read)
        => read.HttpStatus == 429 ? new Outcome(Kind.RateLimited, RetryIn: read.RetryIn) : new Outcome(Kind.Unreadable);

    private static Outcome Fail(string problem) => new(Kind.Problem, problem);

    private static bool TooBig(string? text, int max) => text is not null && Encoding.UTF8.GetByteCount(text) > max;

    // What every outcome that looked at the head has in common.
    private DesignSystemRow Verdict(DesignSystemRow basis, DesignSystemStatus status, HeadRead head, DateTimeOffset now) => basis with
    {
        Status = status, Problem = null, ProblemSha = null, HeadSha = head.Sha, ReadAt = now, RulesVersion = DesignRules.Version,
        NextReadAt = now + DesignRules.ReadEvery, LeaseUntil = null,
    };

    // A head or tree read that did not give an answer. A rate limit changes nothing but when to ask again.
    private async Task<bool> SaveFailureAsync(
        RepoRef repo, DesignSystemRow basis, CommitReadStatus status, int? httpStatus, TimeSpan? retryIn, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (status == CommitReadStatus.Unreadable && httpStatus == 429)
        {
            return await SaveRateLimitedAsync(repo, basis, retryIn, cancellationToken);
        }

        logger.LogInformation("Design: {Repo} is unreadable ({Status}, HTTP {HttpStatus})", repo.Name, status, httpStatus);
        return await SaveUnreadableAsync(basis, now, cancellationToken);
    }

    // Pauses the host and saves the row as it was, due again when the host may be asked again: the same time the projects that only see
    // the pause get.
    private async Task<bool> SaveRateLimitedAsync(RepoRef repo, DesignSystemRow basis, TimeSpan? retryIn, CancellationToken cancellationToken)
    {
        var resume = pause.Pause(repo.Host, retryIn, clock.GetUtcNow());
        logger.LogInformation("Design: {Host} is limiting ShipLean's requests; {Repo} waits until {Until:O}", repo.Host, repo.Name, resume);
        return await SaveWaitingAsync(basis, resume, cancellationToken);
    }

    // The row as it was, due again at nextReadAt. read_at stays where it was; a project never read stays NotRead.
    private Task<bool> SaveWaitingAsync(DesignSystemRow basis, DateTimeOffset nextReadAt, CancellationToken cancellationToken)
        => SaveAsync(basis with { NextReadAt = nextReadAt, LeaseUntil = null }, cancellationToken);

    // The reading, if there is one, stays: a host that can't be reached must not blank a page that was read before.
    private Task<bool> SaveUnreadableAsync(DesignSystemRow basis, DateTimeOffset now, CancellationToken cancellationToken)
        => SaveAsync(basis with { Status = DesignSystemStatus.Unreadable, Problem = null, ProblemSha = null, ReadAt = now, NextReadAt = now + UnreadableWait, LeaseUntil = null }, cancellationToken);

    private async Task<bool> SaveAsync(DesignSystemRow row, CancellationToken cancellationToken)
    {
        await rows.SaveAsync(row, cancellationToken);
        return true;
    }

    // After a pass that threw: the lease goes, and the project waits a normal interval instead of being claimed again at once.
    private async Task ReleaseAsync(Guid projectId)
    {
        var row = await rows.GetAsync(projectId, CancellationToken.None);
        if (row is not null)
        {
            await rows.SaveAsync(row with { LeaseUntil = null, NextReadAt = clock.GetUtcNow() + DesignRules.ReadEvery }, CancellationToken.None);
        }
    }

    private static DesignSystemRow Fresh(Guid projectId, string repoUrl, string branch)
        => new(projectId, repoUrl, branch, DesignSystemStatus.Unreadable, null, null, null, null, null, null, null, null, null, null);

    private async Task<ProjectSetting?> LoadProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ProjectSetting>(new CommandDefinition(ProjectSql, new { projectId }, cancellationToken: cancellationToken));
    }

    private enum Kind
    {
        Ok,
        RateLimited,
        NoManifest,
        Problem,
        Unreadable,
    }

    private sealed record Outcome(Kind Kind, string? Problem = null, DesignReading? Reading = null, TimeSpan? RetryIn = null);

    private sealed record ProjectSetting(bool Enabled, string? RepoUrl, string? Branch);

    // One commit of one repository: its files are read by the commit's sha, and only when its tree lists them (or the tree is cut short).
    private sealed class Ground(RepoRef repo, ICodeHost host, string sha, IReadOnlySet<string> paths, bool truncated)
    {
        internal IReadOnlySet<string> Paths => paths;

        public bool Truncated => truncated;

        public bool Has(string path) => paths.Contains(path);

        public async Task<FileRead> ReadAsync(string path, CancellationToken cancellationToken)
            => Has(path) || truncated ? await host.ReadFileAsync(repo, sha, path, cancellationToken) : new FileRead(CommitReadStatus.Missing, null);
    }
}
