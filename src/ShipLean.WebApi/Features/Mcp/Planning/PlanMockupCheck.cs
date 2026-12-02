using System.Text.RegularExpressions;
using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// UI tasks start from the design. A task is UI when its brief names a path under src/ShipLean.Client/src/ or
// src/ShipLean.Mobile/src/. It must name at least one mock-up (a design/ path ending .png or .html), and every design/ path
// it names must be in the repository on the shared branch (or main); otherwise the plan is refused, naming the task. The line
// `Mock-up: none (no visual change)` opts a task out with a warning.
public static partial class PlanMockupCheck
{
    public const string OptOutLine = "Mock-up: none (no visual change)";

    public static async Task CheckAsync(CapturePlanInput plan, PlanRepoFiles? files, List<PlanFinding> findings, CancellationToken cancellationToken)
    {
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
            if (!designPaths.Any(IsMockup))
            {
                findings.Add(Error(brief,
                    $"{brief.Name} changes UI ({ui.Value}) but names no mock-up. Name its mock-up by path under design/ (.png or .html), merged first, or add the line `{OptOutLine}`."));
                continue;
            }
            if (files is null)
            {
                findings.Add(new PlanFinding(PlanFindingSeverity.Error, "repo",
                    $"{brief.Name} names a mock-up, so pass repo: the repository the plan works in, as `git remote get-url origin` prints it. capture_plan checks the mock-up is there."));
                return;
            }

            foreach (var path in designPaths)
            {
                var file = await files.ReadAsync(path, cancellationToken);
                if (file.Status == CommitReadStatus.Unreadable)
                {
                    return;
                }
                if (file.Status == CommitReadStatus.Missing)
                {
                    findings.Add(Error(brief,
                        $"{brief.Name} names {path}, which isn't in {files.Repo.Name} on {files.Refs}. Merge the mock-up before capturing the plan, or fix the path."));
                }
            }
        }
    }

    private static bool IsMockup(string path)
        => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

    private static bool OptsOut(string markdown)
        => markdown.Split('\n').Any(line => string.Equals(line.Trim().TrimStart('-', '*', ' '), OptOutLine, StringComparison.OrdinalIgnoreCase));

    private static PlanFinding Error(PlanBrief brief, string message) => new(PlanFindingSeverity.Error, brief.Field, message);

    [GeneratedRegex(@"src/ShipLean\.(?:Client|Mobile)/src/[\w./-]*")]
    private static partial Regex UiPath();

    // A path from the repository root into design/, with an extension.
    [GeneratedRegex(@"(?<![\w./-])design/[\w./-]*\w\.[A-Za-z]+\b")]
    private static partial Regex DesignPath();
}
