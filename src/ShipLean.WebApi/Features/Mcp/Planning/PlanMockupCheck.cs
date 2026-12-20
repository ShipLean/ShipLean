using System.Text.RegularExpressions;
using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// UI tasks start from the design. A task is UI when its brief names a path under src/ShipLean.Client/src/ or
// src/ShipLean.Mobile/src/. It must name at least one mock-up, in one of two ways: a design/ path ending .png or .html, which
// must be in the repository on the shared branch (or main), or a line starting `Mock-up:` with file names in backquotes, each
// a live .png or .html file on the plan's Feature. Otherwise the plan is refused, naming the task. The line
// `Mock-up: none (no visual change)` opts a task out with a warning.
public static partial class PlanMockupCheck
{
    public const string OptOutLine = "Mock-up: none (no visual change)";

    // files: the repository, when it can be read; repoUnreadable: the code host can't read it, so design/ paths are skipped
    // (PlanCodeChecks warns). featureFiles: the plan's Feature, null for a Feature the plan creates.
    public static async Task CheckAsync(
        CapturePlanInput plan, PlanRepoFiles? files, bool repoUnreadable, PlanFeatureFiles? featureFiles, List<PlanFinding> findings, CancellationToken cancellationToken)
    {
        var askedForRepo = false;
        var designReadable = !repoUnreadable;
        foreach (var brief in PlanBrief.Of(plan).Where(b => b.IsTask && b.Markdown is not null))
        {
            if (UiPath().Match(brief.Markdown!) is not { Success: true } ui)
            {
                continue;
            }
            if (OptsOut(brief.Markdown!))
            {
                findings.Add(new PlanFinding(PlanFindingSeverity.Warning, brief.Field,
                    $"{brief.Name} changes {ui.Value} with no mock-up ({OptOutLine}). Check it really changes nothing on screen."));
                continue;
            }

            var designPaths = DesignPath().Matches(brief.Markdown!).Select(m => m.Value).Distinct(StringComparer.Ordinal).ToList();
            var featureNames = FeatureNames(brief.Markdown!);
            if (!designPaths.Any(IsMockup) && featureNames.Count == 0)
            {
                findings.Add(Error(brief,
                    $"{brief.Name} changes UI ({ui.Value}) but names no mock-up. Attach its mock-up (.png or .html) to the Feature with attach_file and name it in backquotes on a line that starts with `Mock-up:`, or name a path under design/ merged first, or add the line `{OptOutLine}`."));
                continue;
            }

            foreach (var name in featureNames)
            {
                if (featureFiles is null)
                {
                    findings.Add(Error(brief,
                        $"{brief.Name} names the mock-up {name}, but the Feature doesn't exist yet. Create it with create_feature, attach the mock-up, and pass its key."));
                }
                else if (!featureFiles.Has(name))
                {
                    findings.Add(Error(brief,
                        $"{brief.Name} names the mock-up {name}, which isn't attached to {featureFiles.Key}. Attach it with attach_file, or fix the name."));
                }
            }

            if (designPaths.Count == 0 || !designReadable)
            {
                continue;
            }
            if (files is null)
            {
                if (!askedForRepo)
                {
                    findings.Add(new PlanFinding(PlanFindingSeverity.Error, "repo",
                        $"{brief.Name} names a mock-up under design/, so pass repo: the repository the plan works in, as `git remote get-url origin` prints it. capture_plan checks the mock-up is there."));
                    askedForRepo = true;
                }
                continue;
            }

            foreach (var path in designPaths)
            {
                var file = await files.ReadAsync(path, cancellationToken);
                if (file.Status == CommitReadStatus.Unreadable)
                {
                    designReadable = false;
                    break;
                }
                if (file.Status == CommitReadStatus.Missing)
                {
                    findings.Add(Error(brief,
                        $"{brief.Name} names {path}, which isn't in {files.Repo.Name} on {files.Refs}. Merge the mock-up before capturing the plan, or fix the path."));
                }
            }
        }
    }

    // The .png and .html names, without a folder, in backquotes on the brief's `Mock-up:` lines, once each ignoring letter case.
    private static List<string> FeatureNames(string markdown)
        => [.. markdown.Split('\n')
            .Where(line => MockupLine().IsMatch(line))
            .SelectMany(line => Backquoted().Matches(line).Select(m => m.Groups[1].Value.Trim()))
            .Where(name => name.Length > 0 && !name.Contains('/') && IsMockup(name))
            .DistinctBy(name => name, StringComparer.OrdinalIgnoreCase)];

    private static bool IsMockup(string path)
        => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

    private static bool OptsOut(string markdown)
        => markdown.Split('\n').Any(line => string.Equals(line.Trim().TrimStart('-', '*', ' '), OptOutLine, StringComparison.OrdinalIgnoreCase));

    private static PlanFinding Error(PlanBrief brief, string message) => new(PlanFindingSeverity.Error, brief.Field, message);

    // The line starts with Mock-up:, after a list marker or bold marks: `- Mock-up:`, `**Mock-up:**`, `**Mock-up**:`.
    [GeneratedRegex(@"^[-*\s]*Mock-up(?:\*\*)?:", RegexOptions.IgnoreCase)]
    private static partial Regex MockupLine();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Backquoted();

    [GeneratedRegex(@"src/ShipLean\.(?:Client|Mobile)/src/[\w./-]*")]
    private static partial Regex UiPath();

    // A path from the repository root into design/, with an extension.
    [GeneratedRegex(@"(?<![\w./-])design/[\w./-]*\w\.[A-Za-z]+\b")]
    private static partial Regex DesignPath();
}
