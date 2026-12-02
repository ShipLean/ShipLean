namespace ShipLean.Contracts.TaskChanges;

// A path inside a repository as git writes it: segments joined by '/', no leading or trailing '/', no empty, '.' or '..'
// segment, no backslash or control character. Anything else could step out of the file route on the code host's API.
public static class RepoFilePath
{
    public const int MaxLength = 1024;

    public static bool IsPlain(string? path)
        => !string.IsNullOrEmpty(path)
           && path.Length <= MaxLength
           && !path.Any(c => char.IsControl(c) || c == '\\')
           && path.Split('/').All(segment => segment.Length > 0 && segment is not ("." or ".."));
}
