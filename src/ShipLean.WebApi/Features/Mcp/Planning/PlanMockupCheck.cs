using System.Text.RegularExpressions;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// UI tasks start from the design. A task is UI when its brief names a path under one of the project's UI source folders (General
// settings); a project with none has no check. It must name a mock-up on a line starting `Mock-up:` with file names in
// backquotes, each a live .png or .html file on the plan's Feature. Otherwise the plan is refused, naming the task. The line
// `Mock-up: none (no visual change)` opts a task out with a warning.
public static partial class PlanMockupCheck
{
    public const string OptOutLine = "Mock-up: none (no visual change)";

    // folders: paths from the repository root, without a trailing slash. featureFiles: the plan's Feature, null for a Feature
    // the plan creates.
    public static void Check(CapturePlanInput plan, IReadOnlyList<string> folders, PlanFeatureFiles? featureFiles, List<PlanFinding> findings)
    {
        if (folders.Count == 0)
        {
            return;
        }

        var uiPath = UiPath(folders);
        foreach (var brief in PlanBrief.Of(plan).Where(b => b.IsTask && b.Markdown is not null))
        {
            if (uiPath.Match(brief.Markdown!) is not { Success: true } ui)
            {
                continue;
            }
            if (OptsOut(brief.Markdown!))
            {
                findings.Add(new PlanFinding(PlanFindingSeverity.Warning, brief.Field,
                    $"{brief.Name} changes {ui.Value} with no mock-up ({OptOutLine}). Check it really changes nothing on screen."));
                continue;
            }

            var featureNames = FeatureNames(brief.Markdown!);
            if (featureNames.Count == 0)
            {
                findings.Add(Error(brief,
                    $"{brief.Name} changes UI ({ui.Value}) but names no mock-up. Attach its mock-up (.png or .html) to the Feature with attach_file and name it in backquotes on a line that starts with `Mock-up:`, or add the line `{OptOutLine}`."));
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
        }
    }

    // A path under one of the folders: the folder and a slash, at the start of a path (a leading ./ or / allowed), so src/app
    // matches neither src/application/ nor web/src/app/.
    private static Regex UiPath(IReadOnlyList<string> folders)
        => new($@"(?<![\w./-])(?:\./|/)?(?:{string.Join('|', folders.Select(Regex.Escape))})/[\w./-]*", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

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
}
