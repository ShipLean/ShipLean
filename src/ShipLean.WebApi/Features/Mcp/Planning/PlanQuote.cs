using System.Text.RegularExpressions;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// A fenced block in a brief whose info string is `quote path=<repo path>`: lines that must appear, in order and whitespace-
// trimmed, in that file on the shared branch. Blank lines in the block are skipped. A quote inside another fenced block (an
// example of the format) is not a quote.
public sealed partial record PlanQuote(string Path, IReadOnlyList<string> Lines)
{
    public static IReadOnlyList<PlanQuote> Parse(string? markdown)
    {
        var quotes = new List<PlanQuote>();
        if (string.IsNullOrEmpty(markdown))
        {
            return quotes;
        }

        string? fence = null;
        string? path = null;
        List<string>? lines = null;
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (fence is not null)
            {
                if (Closes(line, fence))
                {
                    if (path is not null)
                    {
                        quotes.Add(new PlanQuote(path, lines!));
                    }
                    fence = null;
                    path = null;
                    lines = null;
                }
                else if (lines is not null && line.Trim() is { Length: > 0 } text)
                {
                    lines.Add(text);
                }
                continue;
            }

            var open = FenceOpen().Match(line);
            if (!open.Success)
            {
                continue;
            }
            fence = open.Groups["fence"].Value;
            if (QuoteInfo().Match(open.Groups["info"].Value) is { Success: true } info)
            {
                path = info.Groups["path"].Value.Trim('"', '\'');
                lines = [];
            }
        }

        return quotes;
    }

    private static bool Closes(string line, string fence)
    {
        var trimmed = line.TrimStart(' ');
        if (line.Length - trimmed.Length > 3)
        {
            return false;
        }
        var run = trimmed.Length - trimmed.TrimStart(fence[0]).Length;
        return run >= fence.Length && trimmed[run..].Trim().Length == 0;
    }

    [GeneratedRegex(@"^ {0,3}(?<fence>`{3,}|~{3,})(?<info>[^`]*)$")]
    private static partial Regex FenceOpen();

    [GeneratedRegex(@"^\s*quote\s+path=(?<path>\S+)\s*$")]
    private static partial Regex QuoteInfo();
}
