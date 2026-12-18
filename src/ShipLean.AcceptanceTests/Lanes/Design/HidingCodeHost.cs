using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport.TaskChanges;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// The fake code host with one folder of every repository hidden from the tree and from file reads, for a journey that needs a
// check to fail (acme/aurora without design/screens/ fails check 2.2). Nothing is hidden until Hide is called.
public sealed class HidingCodeHost(FakeCodeHost inner) : ICodeHost
{
    private string? _folder;

    public void Hide(string folder) => _folder = folder;

    public void ShowAll() => _folder = null;

    private bool IsHidden(string path) => _folder is not null && path.StartsWith(_folder, StringComparison.Ordinal);

    public Task<CommitRead> ReadCommitAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadCommitAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadPatchAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadPatchAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadRangePatchAsync(RepoRef repo, string baseSha, string headSha, CancellationToken cancellationToken = default)
        => inner.ReadRangePatchAsync(repo, baseSha, headSha, cancellationToken);

    public Task<HeadRead> ReadHeadAsync(RepoRef repo, string branch, CancellationToken cancellationToken = default)
        => inner.ReadHeadAsync(repo, branch, cancellationToken);

    public async Task<FileRead> ReadFileAsync(RepoRef repo, string gitRef, string path, CancellationToken cancellationToken = default)
        => IsHidden(path) ? new FileRead(CommitReadStatus.Missing, null) : await inner.ReadFileAsync(repo, gitRef, path, cancellationToken);

    public async Task<TreeRead> ReadTreeAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadTreeAsync(repo, sha, cancellationToken);
        return read with { Paths = [.. read.Paths.Where(path => !IsHidden(path))] };
    }
}
