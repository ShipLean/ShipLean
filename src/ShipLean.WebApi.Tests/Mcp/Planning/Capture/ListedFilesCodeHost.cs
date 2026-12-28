using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport.TaskChanges;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// The fake host with branches whose file lists a test sets: a branch is Missing until Put names it, and its head sha is its own
// name. File reads and the repositories the fake can't read stay the fake's.
public sealed class ListedFilesCodeHost(FakeCodeHost inner) : ICodeHost
{
    private readonly Dictionary<string, string[]> _branches = new(StringComparer.Ordinal);

    // What a tree read answers instead of Found, such as Unreadable for a listing that is too large.
    public CommitReadStatus TreeStatus { get; set; }

    public bool Truncated { get; set; }

    private readonly List<string> _reads = [];

    // Every head and tree read, in order, such as "head main".
    public IReadOnlyList<string> Reads => _reads;

    public void Reset()
    {
        _branches.Clear();
        _reads.Clear();
        TreeStatus = CommitReadStatus.Found;
        Truncated = false;
    }

    public void Put(string branch, params string[] paths) => _branches[branch] = paths;

    public async Task<HeadRead> ReadHeadAsync(RepoRef repo, string branch, CancellationToken cancellationToken = default)
    {
        _reads.Add($"head {branch}");
        var read = await inner.ReadHeadAsync(repo, branch, cancellationToken);
        if (read.Status == CommitReadStatus.Unreadable)
        {
            return read;
        }
        return _branches.ContainsKey(branch) ? new HeadRead(CommitReadStatus.Found, branch, null) : new HeadRead(CommitReadStatus.Missing, null, null);
    }

    public Task<TreeRead> ReadTreeAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
    {
        _reads.Add($"tree {sha}");
        return Task.FromResult(TreeStatus == CommitReadStatus.Found
            ? new TreeRead(CommitReadStatus.Found, _branches[sha], Truncated)
            : new TreeRead(TreeStatus, [], false));
    }

    public Task<FileRead> ReadFileAsync(RepoRef repo, string gitRef, string path, CancellationToken cancellationToken = default)
        => inner.ReadFileAsync(repo, gitRef, path, cancellationToken);

    public Task<CommitRead> ReadCommitAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadCommitAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadPatchAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadPatchAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadRangePatchAsync(RepoRef repo, string baseSha, string headSha, CancellationToken cancellationToken = default)
        => inner.ReadRangePatchAsync(repo, baseSha, headSha, cancellationToken);
}
