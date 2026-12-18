namespace ShipLean.Contracts.TaskChanges;

// Reads commits and patches from GitHub or GitLab with the instance token. Patches are cached for a day.
public interface ICodeHost
{
    // sha is 7 to 64 hex characters; a prefix resolves to the full sha in Meta.
    Task<CommitRead> ReadCommitAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default);

    // Against the first parent, or against the empty tree for a root commit. Git unified diff text.
    Task<PatchRead> ReadPatchAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default);

    // The combined base..head.
    Task<PatchRead> ReadRangePatchAsync(RepoRef repo, string baseSha, string headSha, CancellationToken cancellationToken = default);

    // The file at path (RepoFilePath.IsPlain, or Missing) on gitRef, a branch, tag or sha. Never cached: a branch moves.
    Task<FileRead> ReadFileAsync(RepoRef repo, string gitRef, string path, CancellationToken cancellationToken = default);

    // The newest commit of a branch. Never cached: a branch moves. A branch the repository lacks is Missing.
    Task<HeadRead> ReadHeadAsync(RepoRef repo, string branch, CancellationToken cancellationToken = default);

    // Every file path of a commit. Never cached. Truncated: the host did not list everything.
    Task<TreeRead> ReadTreeAsync(RepoRef repo, string sha, CancellationToken cancellationToken = default);
}
