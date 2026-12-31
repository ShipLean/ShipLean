using System.Text.RegularExpressions;

namespace ShipLean.Application.Plans;

// A branch name every brief puts in git commands: plain characters only, and git's own ref rules for them.
public static partial class GitBranchName
{
    public const int MaxLength = 200;

    public static string Rule { get; } =
        $"use letters, digits, '.', '_', '-' and '/' only, at most {MaxLength} characters, not starting with '-', '.' or '/', with no '..' or '//', and not ending with '/', '.' or '.lock'";

    public static bool IsPlain(string branch)
        => branch.Length <= MaxLength
            && Characters().IsMatch(branch)
            && branch[0] is not ('-' or '.' or '/')
            && !branch.Contains("..", StringComparison.Ordinal)
            && !branch.Contains("//", StringComparison.Ordinal)
            && !branch.Contains("/.", StringComparison.Ordinal)
            && !branch.EndsWith('/') && !branch.EndsWith('.') && !branch.EndsWith(".lock", StringComparison.Ordinal);

    [GeneratedRegex(@"^[A-Za-z0-9._/-]+\z")]
    private static partial Regex Characters();
}
