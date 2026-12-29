using System.Globalization;
using System.Text;
using ShipLean.Application.Plans;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.WebApi.Features.Mcp.Planning.Reports;

// The Report comment: the marker line with the status, then each field the agent filled in as a Markdown section.
internal static class ReportBody
{
    public static string Build(ReportStatus status, string? blockedReason, IReadOnlyList<ReportCommitLine> commits, string? prUrl, ReportFields fields)
    {
        var body = new StringBuilder(PlanMarkers.Report(status.ToString().ToLowerInvariant()));
        Section(body, "Blocked", blockedReason);
        Section(body, "Commits", Bullets(commits.Select(CommitLine)));
        Section(body, "Pull request", prUrl?.Trim());
        Section(body, "Tests run", Bullets(fields.TestsRun));
        Section(body, "Acceptance tests", Bullets(fields.AcceptanceTests));
        Section(body, "Config files changed", fields.ConfigFilesChanged);
        Section(body, "Red tests", fields.RedTests);
        Section(body, "Context used", fields.Context is { } context ? ContextLine(context) : null);
        Section(body, "Public surface", fields.PublicSurface);
        Section(body, "Decisions", fields.Decisions);
        Section(body, "Gotchas", fields.Gotchas);
        Section(body, "Left undone", Bullets(fields.LeftUndone));
        Section(body, "Temporary behaviour", fields.TemporaryBehaviour);
        if (fields.ConstraintNotMet?.Trim() != blockedReason)
        {
            Section(body, "Constraint not met", fields.ConstraintNotMet);
        }
        return body.ToString();
    }

    // "140k tokens, measured. 43k at the start. Compacted once." or "about 75k tokens, a guess."
    private static string ContextLine(ContextReport context)
    {
        var used = context.UsedK.ToString(CultureInfo.InvariantCulture);
        var line = new StringBuilder(context.Measured ? $"{used}k tokens, measured." : $"about {used}k tokens, a guess.");
        if (context.StartK is { } start)
        {
            line.Append(CultureInfo.InvariantCulture, $" {start}k at the start.");
        }
        if (context.Compactions is { } compactions)
        {
            line.Append(compactions switch
            {
                0 => " Not compacted.",
                1 => " Compacted once.",
                2 => " Compacted twice.",
                _ => string.Create(CultureInfo.InvariantCulture, $" Compacted {compactions} times."),
            });
        }
        return line.ToString();
    }

    private static string CommitLine(ReportCommitLine commit)
    {
        var subject = string.IsNullOrWhiteSpace(commit.Subject) ? string.Empty : commit.Subject.Trim() + " ";
        return $"`{commit.Sha[..7].ToLowerInvariant()}` {subject}({commit.Where})";
    }

    private static string? Bullets(IEnumerable<string> lines)
    {
        var kept = lines.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => $"- {l.Trim()}").ToList();
        return kept.Count == 0 ? null : string.Join('\n', kept);
    }

    private static void Section(StringBuilder body, string heading, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            body.Append("\n\n## ").Append(heading).Append('\n').Append(text.Trim());
        }
    }
}

// A commit as the report lists it: where it lives is its address, or else the repository the agent named.
internal sealed record ReportCommitLine(string Sha, string? Subject, string Where);
