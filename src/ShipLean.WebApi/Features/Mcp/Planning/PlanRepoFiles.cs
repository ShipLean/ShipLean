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

    // Every file on the shared branch, or on main before the shared branch exists: two or three requests on GitHub (GitLab pages
    // the listing) however many paths a check looks up. Null when the code host can't read the repository. A listing that fails
    // once the branch was found (too large, too slow) comes back empty and not Complete, and the other reads go on.
    public async Task<PlanRepoTree?> ListAsync(CancellationToken cancellationToken)
    {
        if (Unreadable)
        {
            return null;
        }

        var head = await host.ReadHeadAsync(repo, sharedBranch, cancellationToken);
        var gitRef = sharedBranch;
        if (head.Status == CommitReadStatus.Missing && sharedBranch != MainBranch)
        {
            head = await host.ReadHeadAsync(repo, MainBranch, cancellationToken);
            gitRef = MainBranch;
        }
        if (head.Status == CommitReadStatus.Unreadable)
        {
            Unreadable = true;
            return null;
        }

        var tree = head.Sha is null ? new TreeRead(CommitReadStatus.Missing, [], false) : await host.ReadTreeAsync(repo, head.Sha, cancellationToken);
        return new PlanRepoTree(tree.Paths.ToHashSet(StringComparer.Ordinal), tree.Status == CommitReadStatus.Found && !tree.Truncated, gitRef);
    }

    // "feat/x or main", the refs a missing file was looked for on.
    public string Refs => sharedBranch == MainBranch ? MainBranch : $"{sharedBranch} or {MainBranch}";
}
