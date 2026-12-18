using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport.TaskChanges;

namespace ShipLean.WebApi.Tests.Design.Reading;

// The fake host with a head and a file list a test can change: acme/aurora's tree, minus Hidden, at whatever sha Head says.
public sealed class ScriptedCodeHost(FakeCodeHost inner) : ICodeHost
{
    public string? Head { get; set; }

    // Runs at every head read, for a test that looks at the database in the middle of a pass.
    public Func<Task>? OnHeadRead { get; set; }

    private readonly HashSet<string> _hidden = [];

    public void Hide(string path) => _hidden.Add(path);

    public void ShowAll() => _hidden.Clear();

    public FakeCodeHost Fake => inner;

    public Task<CommitRead> ReadCommitAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadCommitAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadPatchAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
        => inner.ReadPatchAsync(repo, sha, cancellationToken);

    public Task<PatchRead> ReadRangePatchAsync(RepoRef repo, string baseSha, string headSha, CancellationToken cancellationToken = default)
        => inner.ReadRangePatchAsync(repo, baseSha, headSha, cancellationToken);

    public async Task<FileRead> ReadFileAsync(RepoRef repo, string gitRef, string path, CancellationToken cancellationToken = default)
        => _hidden.Contains(path) ? new FileRead(CommitReadStatus.Missing, null) : await inner.ReadFileAsync(repo, "main", path, cancellationToken);

    public async Task<HeadRead> ReadHeadAsync(RepoRef repo, string branch, CancellationToken cancellationToken = default)
    {
        if (OnHeadRead is { } hook)
        {
            await hook();
        }

        var read = await inner.ReadHeadAsync(repo, branch, cancellationToken);
        return Head is { } sha && read.Status == CommitReadStatus.Found ? read with { Sha = sha } : read;
    }

    public async Task<TreeRead> ReadTreeAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadTreeAsync(repo, "main", cancellationToken);
        return read with { Paths = [.. read.Paths.Where(path => !_hidden.Contains(path))] };
    }
}
