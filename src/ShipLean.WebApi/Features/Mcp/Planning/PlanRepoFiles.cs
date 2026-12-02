using ShipLean.Contracts.TaskChanges;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// The files of the repository a plan works in, for one preview. Each path is read on the shared branch, and on main when the
// shared branch has no such file (the branch usually doesn't exist until the plan launches). Each path is read once, and once
// the code host can't read the repository nothing more is asked of it.
public sealed class PlanRepoFiles(ICodeHost host, RepoRef repo, string sharedBranch)
{
    public const string MainBranch = "main";

    private readonly Dictionary<string, PlanRepoFile> _reads = new(StringComparer.Ordinal);

    public RepoRef Repo => repo;

    public string SharedBranch => sharedBranch;

    // True once a read came back Unreadable.
    public bool Unreadable { get; private set; }

    public async Task<PlanRepoFile> ReadAsync(string path, CancellationToken cancellationToken)
    {
        if (Unreadable)
        {
            return new PlanRepoFile(CommitReadStatus.Unreadable, null, sharedBranch);
        }
        if (_reads.TryGetValue(path, out var known))
        {
            return known;
        }

        var read = await host.ReadFileAsync(repo, sharedBranch, path, cancellationToken);
        var gitRef = sharedBranch;
        if (read.Status == CommitReadStatus.Missing && sharedBranch != MainBranch)
        {
            read = await host.ReadFileAsync(repo, MainBranch, path, cancellationToken);
            gitRef = MainBranch;
        }

        Unreadable = read.Status == CommitReadStatus.Unreadable;
        var file = new PlanRepoFile(read.Status, read.Text, gitRef);
        _reads[path] = file;
        return file;
    }

    // "feat/x or main", the refs a missing file was looked for on.
    public string Refs => sharedBranch == MainBranch ? MainBranch : $"{sharedBranch} or {MainBranch}";
}
