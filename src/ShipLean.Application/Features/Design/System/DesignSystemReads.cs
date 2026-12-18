using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Core;

namespace ShipLean.Application.Features.Design;

// The stored row as the web and MCP read it: labels in the viewer's zone, the tiers with their checks, the headline and the prompts.
public sealed class DesignSystemReads(
    NpgsqlDataSource dataSource, IDesignGate gate, DesignSystemRows rows, IRepoAddresses addresses, IDesignCheckStories stories,
    TimeProvider clock, IViewerZone viewerZone) : IDesignSystemReads
{
    private const string DefaultBranch = "main";

    private const string ProjectSql = "SELECT key, repo_url AS repoUrl, repo_base_branch AS branch FROM project WHERE id = @projectId";

    private const string SetupPrompt =
        $"Add a design system manifest to this repo. Follow the ShipLean design system standard ({DesignRules.StandardUrl}) and write {DesignRules.ManifestPath} for what is already here. Map our token names to the role names. Don’t rename or move anything. Finish by listing which DS1 checks still fail.";

    public async Task<DesignSystemDto> GetAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var project = await LoadProjectAsync(projectId, cancellationToken);
        if (string.IsNullOrWhiteSpace(project.RepoUrl))
        {
            return new DesignSystemDto(DesignSystemStatus.NoRepository, null, null, null, null);
        }

        var branch = string.IsNullOrWhiteSpace(project.Branch) ? DefaultBranch : project.Branch;
        var repo = await TryParseAsync(project.RepoUrl, cancellationToken);
        var row = await CurrentRowAsync(projectId, project.RepoUrl, branch, cancellationToken);
        var name = repo?.Name ?? project.RepoUrl;
        if (row is null)
        {
            return new DesignSystemDto(DesignSystemStatus.NotRead, Source(repo, project.RepoUrl, branch, null), null, null, null);
        }

        var source = Source(repo, project.RepoUrl, branch, row);
        return row.Status switch
        {
            DesignSystemStatus.Ok => new DesignSystemDto(row.Status, source, null, null, await DetailAsync(projectId, project.Key, name, row, cancellationToken)),
            DesignSystemStatus.Stale => new DesignSystemDto(row.Status, source, Problem(repo, branch, row), null, await DetailAsync(projectId, project.Key, name, row, cancellationToken)),
            DesignSystemStatus.Broken => new DesignSystemDto(row.Status, source, Problem(repo, branch, row), BrokenPrompt(name, row), null),
            DesignSystemStatus.NoManifest => new DesignSystemDto(row.Status, source, null, SetupPrompt, null),
            DesignSystemStatus.Unreadable when row.Reading is not null => new DesignSystemDto(row.Status, source, null, null, await DetailAsync(projectId, project.Key, name, row, cancellationToken)),
            _ => new DesignSystemDto(row.Status, source, null, null, null),
        };
    }

    public async Task<string?> ReadmeAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var project = await LoadProjectAsync(projectId, cancellationToken);
        if (string.IsNullOrWhiteSpace(project.RepoUrl))
        {
            return null;
        }

        var branch = string.IsNullOrWhiteSpace(project.Branch) ? DefaultBranch : project.Branch;
        return (await CurrentRowAsync(projectId, project.RepoUrl, branch, cancellationToken))?.Reading?.Readme;
    }

    private async Task<ProjectRow> LoadProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ProjectRow>(new CommandDefinition(ProjectSql, new { projectId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Project not found.");
    }

    // The row counts only when it was read from the project's current repository and branch, and a look was made.
    private async Task<DesignSystemRow?> CurrentRowAsync(Guid projectId, string repoUrl, string branch, CancellationToken cancellationToken)
    {
        var row = await rows.GetAsync(projectId, cancellationToken);
        return row is { ReadAt: not null } && row.RepoUrl == repoUrl && row.Branch == branch ? row : null;
    }

    // ProjectAgentRules.RepoUrl accepts more than IRepoAddresses does, so an address it refuses still answers, as it was typed.
    private async Task<RepoRef?> TryParseAsync(string repoUrl, CancellationToken cancellationToken)
    {
        try
        {
            return await addresses.ParseAsync(repoUrl, cancellationToken);
        }
        catch (ApiException)
        {
            return null;
        }
    }

    private DesignSourceDto Source(RepoRef? repo, string repoUrl, string branch, DesignSystemRow? row)
    {
        var now = clock.GetUtcNow();
        var zone = viewerZone.Zone;
        var sha = row?.Reading is null ? null : row.Sha;
        return new DesignSourceDto(
            repo?.Name ?? repoUrl, repo?.WebUrl ?? repoUrl, branch, DesignRules.ManifestPath,
            repo is null ? repoUrl : DesignLinks.FileUrl(repo, branch, DesignRules.ManifestPath),
            sha is null ? null : Short(sha),
            sha is null || repo is null ? null : repo.CommitUrl(sha),
            sha is null || row?.CommittedAt is null ? null : DisplayDate.Relative(row.CommittedAt.Value, now, zone),
            row?.ReadAt is null ? null : DisplayDate.Relative(row.ReadAt.Value, now, zone));
    }

    private static DesignProblemDto Problem(RepoRef? repo, string branch, DesignSystemRow row)
    {
        var sha = row.ProblemSha ?? row.HeadSha ?? string.Empty;
        return new DesignProblemDto(
            $"{DesignRules.ManifestPath} on {branch} at {Short(sha)} {row.Problem}.", Short(sha),
            repo is null ? string.Empty : DesignLinks.FileUrl(repo, sha, DesignRules.ManifestPath));
    }

    private static string BrokenPrompt(string repo, DesignSystemRow row)
        => $"Fix {DesignRules.ManifestPath} in {repo}: it {row.Problem}. Follow {DesignRules.StandardUrl}.";

    private async Task<DesignSystemDetailDto> DetailAsync(Guid projectId, string projectKey, string repo, DesignSystemRow row, CancellationToken cancellationToken)
    {
        var reading = row.Reading ?? throw new InvalidOperationException($"Design system row {projectId} is {row.Status} with no reading.");
        var open = await stories.OpenAsync(projectId, cancellationToken);
        var results = reading.Checks.ToDictionary(c => c.Id);
        var tiers = DesignCheckCatalogue.Tiers.Select(tier => new DesignTierDto(
            tier.Id, tier.Name, tier.What,
            tier.Checks.Count(c => results.TryGetValue(c.Id, out var r) && r.State is DesignCheckState.Pass or DesignCheckState.Claimed),
            [.. tier.Checks.Select(c => Check(c, results.GetValueOrDefault(c.Id), open, repo))])).ToList();
        return new DesignSystemDetailDto(
            reading.Name, reading.Look, reading.Tier, TierLabel(reading.Tier), Headline(tiers), tiers, reading.Roles, reading.Scales,
            reading.FontBody, reading.FontMono, reading.Logos, reading.TokensCss, AgentFiles(reading),
            $"Make a one-page report on this week’s work in the {reading.Name} look. Call design_system for {projectKey} first.");
    }

    private static DesignCheckDto Check(DesignCheckInfo info, DesignCheckResult? result, IReadOnlyDictionary<string, string> open, string repo)
    {
        var state = result?.State ?? DesignCheckState.NotReported;
        var found = result?.Found ?? string.Empty;
        var fix = state == DesignCheckState.Fail
            ? $"Fix a design system check in {repo}. Check {info.Id} {info.Name} fails: {found}. The rule: {info.Rule} The standard is {DesignRules.StandardUrl}. Don't rename tokens, and don't change how any screen looks unless the rule asks for it. Open a pull request."
            : null;
        return new DesignCheckDto(info.Id, info.Name, state, found, fix, open.GetValueOrDefault(info.Id));
    }

    private static string TierLabel(int tier)
    {
        var info = tier is >= 1 and <= 4 ? DesignCheckCatalogue.Tiers[tier - 1] : null;
        return info is null ? "Below DS1" : $"{info.Id} {info.Name}";
    }

    // About the first tier that isn't complete: its failing checks and the ones nobody reports.
    private static string Headline(IReadOnlyList<DesignTierDto> tiers)
    {
        var next = tiers.FirstOrDefault(t => t.Passed < t.Checks.Count);
        if (next is null)
        {
            return "Every check passes.";
        }

        var failing = next.Checks.Count(c => c.State == DesignCheckState.Fail);
        var unreported = next.Checks.Count(c => c.State == DesignCheckState.NotReported);
        var parts = new List<string>();
        if (failing > 0)
        {
            parts.Add(failing == 1 ? "1 check fails" : $"{failing} checks fail");
        }

        if (unreported > 0)
        {
            parts.Add(unreported == 1 ? "1 isn’t reported" : $"{unreported} aren’t reported");
        }

        return $"{string.Join(" and ", parts)} before it reaches {next.Id}.";
    }

    private static List<DesignAgentFileDto> AgentFiles(DesignReading reading)
    {
        var files = new List<DesignAgentFileDto> { new("tokens", reading.TokensPath) };
        if (reading.ReadmePath is not null)
        {
            files.Add(new("rules", reading.ReadmePath));
        }

        var logo = reading.Logos.FirstOrDefault();
        if (logo is not null)
        {
            files.Add(new("logo", logo.Path[..Math.Max(logo.Path.LastIndexOf('/'), 0)]));
        }

        files.AddRange(reading.ScreenFolders.Select(folder => new DesignAgentFileDto("screens", folder)));
        return files;
    }

    private static string Short(string sha) => sha.Length <= 8 ? sha : sha[..8];

    private sealed record ProjectRow(string Key, string? RepoUrl, string? Branch);
}
