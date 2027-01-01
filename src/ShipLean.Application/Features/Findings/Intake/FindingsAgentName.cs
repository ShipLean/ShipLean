using System.Text.RegularExpressions;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings.Intake;

// The name of the agent that made a tool call (K3), from clientInfo, then originator, then userAgent. What is stored is a
// known name, or the client's own name without its version, never the text as it came.
internal static partial class FindingsAgentName
{
    private const int LongestRead = 300;
    private const int LongestName = 60;
    private const string Unknown = "Unknown";

    public static string From(FindingsEventAgentDto? agent)
        => new[] { agent?.ClientInfo, agent?.Originator, agent?.UserAgent }.Select(Name).FirstOrDefault(name => name is not null) ?? Unknown;

    private static string? Name(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var read = text[..Math.Min(text.Length, LongestRead)].Trim();
        return Known(read) ?? Own(read);
    }

    private static string? Known(string text)
    {
        if (text.StartsWith("claude-code", StringComparison.OrdinalIgnoreCase))
        {
            return "Claude Code";
        }

        if (text.StartsWith("co" + "dex", StringComparison.OrdinalIgnoreCase))
        {
            return "Codex CLI";
        }

        return text.StartsWith("cursor", StringComparison.OrdinalIgnoreCase) ? "Cursor" : null;
    }

    private static string? Own(string text)
    {
        // An npm name is "@scope/client": the scope is not the client's name, and its "/" starts no version.
        var named = text.StartsWith('@') ? text[(text.IndexOf('/', StringComparison.Ordinal) + 1)..] : text;
        var end = named.AsSpan().IndexOfAny('/', '(');
        var beforeVersion = end < 0 ? named : named[..end];
        var kept = string.Concat(beforeVersion.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '.' or '_' or '-')).Trim();
        var name = TrailingVersion().Replace(kept, string.Empty);
        name = name[..Math.Min(name.Length, LongestName)].Trim();
        return name.Length > 0 ? name : null;
    }

    // The last part after a space when it starts with a digit, or v and a digit ("name 2"), and, after any separator, what
    // has a dot between two numbers ("name-v2.0-beta"). A name that is only such a part has nothing before it to cut at.
    [GeneratedRegex(@"( +v?[0-9][^ ]*|[ _-]+v?[0-9]+\.[0-9]+[A-Za-z0-9._-]*)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex TrailingVersion();
}
