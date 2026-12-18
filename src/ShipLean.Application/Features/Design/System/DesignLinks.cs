using ShipLean.Contracts.TaskChanges;

namespace ShipLean.Application.Features.Design;

// Web addresses of a file in a repository, for the links on Design › Overview.
public static class DesignLinks
{
    // GitHub: /o/r/blob/ref/path. GitLab: /o/r/-/blob/ref/path.
    public static string FileUrl(RepoRef repo, string reference, string path)
        => repo.Provider == CodeProvider.Gitlab ? $"{repo.WebUrl}/-/blob/{reference}/{path}" : $"{repo.WebUrl}/blob/{reference}/{path}";
}
