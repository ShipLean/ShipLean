using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// A task that owns a source file owns the specs beside it (SpecEndings), so the change ships with its tests. Each task's
// owned_files are looked up in one listing of the repository on the shared branch (or main before the branch exists): a spec
// that is there and that the task doesn't own is an error naming the task and the spec. An entry that names no single file
// would pass unchecked, so it is an error too. A new file has no spec there yet, so it passes.
public static class PlanOwnedSpecCheck
{
    // <name>.tsx has its specs in <name>.spec.tsx and so on, in the same folder.
    private static readonly string[] SpecEndings = [".spec.tsx", ".phone.spec.tsx", ".test.ts", ".test.tsx"];

    public static async Task CheckAsync(CapturePlanInput plan, PlanRepoFiles? files, List<PlanFinding> findings, CancellationToken cancellationToken)
    {
        var tasks = (plan.Stories ?? [])
            .SelectMany((story, s) => (story.Tasks ?? []).Select((task, t) => (Field: $"stories[{s}].tasks[{t}].owned_files", Name: $"Task \"{task.Title}\"", Owned: task.OwnedFiles ?? [])))
            .Where(task => task.Owned.Count > 0)
            .ToList();
        if (tasks.Count == 0)
        {
            return;
        }
        if (files is null)
        {
            findings.Add(new PlanFinding(PlanFindingSeverity.Error, "repo",
                $"{tasks[0].Name} lists owned_files, so pass repo: the repository the plan works in, as `git remote get-url origin` prints it. capture_plan checks the specs beside them."));
            return;
        }
        if (await files.ListAsync(cancellationToken) is not { } tree)
        {
            return;
        }

        foreach (var (field, name, entries) in tasks)
        {
            var owned = entries.Select(entry => entry?.Trim() ?? "").ToHashSet(StringComparer.Ordinal);
            foreach (var path in owned)
            {
                if (!RepoFilePath.IsPlain(path) || path.AsSpan().ContainsAny("*?{}") || IsFolder(path, tree))
                {
                    findings.Add(new PlanFinding(PlanFindingSeverity.Error, field,
                        $"{name} owns \"{path}\", which is not one file: list each file by its path from the repository root, such as src/App/File.cs, with no folders or patterns."));
                    continue;
                }

                var missing = SpecsOf(path).Where(spec => tree.Paths.Contains(spec) && !owned.Contains(spec)).ToList();
                if (missing.Count > 0)
                {
                    findings.Add(new PlanFinding(PlanFindingSeverity.Error, field,
                        $"{name} owns {path} but not {string.Join(" or ", missing)} beside it in {files.Repo.Name} on {tree.Ref}. Add it to the task's owned_files, so the change ships with its tests."));
                }
            }
        }

        if (!tree.Complete)
        {
            findings.Add(new PlanFinding(PlanFindingSeverity.Warning, "repo",
                $"ShipLean couldn't list every file of {files.Repo.Name} on {tree.Ref}, so it may have missed a spec beside an owned file. Check them yourself."));
        }
    }

    private static bool IsFolder(string path, PlanRepoTree tree)
    {
        var inside = path + "/";
        return !tree.Paths.Contains(path) && tree.Paths.Any(file => file.StartsWith(inside, StringComparison.Ordinal));
    }

    private static IEnumerable<string> SpecsOf(string path)
    {
        var dot = path.LastIndexOf('.');
        var name = dot > path.LastIndexOf('/') ? path[..dot] : path;
        return SpecEndings.Select(ending => name + ending);
    }
}
