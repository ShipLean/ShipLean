using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// The quote blocks (```quote path=...```) of the common brief and the task briefs, checked against the repository: the file
// must exist on the shared branch (or main) and the block's lines must appear in it in order, whitespace-trimmed. Each
// broken quote is an error naming the brief, the path and the first line that doesn't match. With no repository to read,
// a plan that quotes is refused; a repository the code host can't read skips the check (PlanCodeChecks warns).
public static class PlanQuoteCheck
{
    public static async Task CheckAsync(CapturePlanInput plan, PlanRepoFiles? files, List<PlanFinding> findings, CancellationToken cancellationToken)
    {
        var quoted = PlanBrief.Of(plan).Select(brief => (Brief: brief, Quotes: PlanQuote.Parse(brief.Markdown))).Where(b => b.Quotes.Count > 0).ToList();
        if (quoted.Count == 0)
        {
            return;
        }
        if (files is null)
        {
            findings.Add(new PlanFinding(PlanFindingSeverity.Error, "repo",
                $"{quoted[0].Brief.Name} quotes a file (```quote path=...```), so pass repo: the repository the plan works in, as `git remote get-url origin` prints it. capture_plan checks every quote against it."));
            return;
        }

        foreach (var (brief, quotes) in quoted)
        {
            foreach (var quote in quotes)
            {
                if (!RepoFilePath.IsPlain(quote.Path))
                {
                    findings.Add(Error(brief, $"{brief.Name} quotes \"{quote.Path}\", which is not a path in the repository: write it from the repository root, such as src/App/File.cs."));
                    continue;
                }

                var file = await files.ReadAsync(quote.Path, cancellationToken);
                if (file.Status == CommitReadStatus.Unreadable)
                {
                    return;
                }
                if (file.Status == CommitReadStatus.Missing)
                {
                    findings.Add(Error(brief, $"{brief.Name} quotes {quote.Path}, which isn't in {files.Repo.Name} on {files.Refs}. Check the path and its extension."));
                    continue;
                }
                if (FirstUnmatched(quote.Lines, file.Text ?? "") is { } line)
                {
                    findings.Add(Error(brief, $"{brief.Name} quotes {quote.Path}, but this line isn't in it on {file.Ref} (in the quote's order): \"{line}\". Copy the quote from the file."));
                }
            }
        }
    }

    // The first quoted line not found in the file after the line before it matched, or null when all are there in order.
    private static string? FirstUnmatched(IReadOnlyList<string> quoted, string text)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).ToList();
        var next = 0;
        foreach (var line in quoted)
        {
            var at = lines.IndexOf(line, next);
            if (at < 0)
            {
                return line;
            }
            next = at + 1;
        }
        return null;
    }

    private static PlanFinding Error(PlanBrief brief, string message) => new(PlanFindingSeverity.Error, brief.Field, message);
}
