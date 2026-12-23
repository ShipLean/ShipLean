using System.Globalization;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.Application.Features.Retros.Analysis.Record;

// The text of an action item (C3), from what the agent said about it and what ShipLean derived from the points. Sources is the label of each point an example names.
internal static class RetroActionBodyComposer
{
    public static RetroActionBody Compose(RetroActionBrief brief, RetroAnalysisFix fix, RetroEvidence evidence, IReadOnlyDictionary<Guid, string> sources)
    {
        var sections = Sections(brief, fix, evidence, sources);
        var criteria = brief.AcceptanceCriteria.Select(criterion => criterion.Trim()).ToList();
        var options = brief.Options.Select(option => OneLine(option.Name)).ToList();
        var recommended = OneLine(brief.Options.First(option => option.Recommended).Name);
        return new RetroActionBody(
            sections,
            criteria,
            $"Which option should this action item take? Recommended: {recommended}.",
            options,
            $"More evidence from a retro analysis for: {OneLine(fix.Title)}\n\n{sections}\n\n## Acceptance criteria\n\n{Bullets(criteria.Select(OneLine))}");
    }

    private static string Sections(RetroActionBrief brief, RetroAnalysisFix fix, RetroEvidence evidence, IReadOnlyDictionary<Guid, string> sources)
    {
        var sections = new List<string> { $"## Problem\n\n{brief.Problem.Trim()}" };
        if (fix.Enforcement == RetroEnforcement.Partly)
        {
            sections.Add($"Partly covered today by: {OneLine(fix.EnforcedBy!)}");
        }

        sections.Add($"## What it looks like\n\n{Bullets(brief.Examples.Select(example => $"**{sources[example.Point]}:** {OneLine(example.Text)}"))}");
        sections.Add($"## Options\n\n{string.Join('\n', brief.Options.Select(Option))}");
        if (brief.Questions.Count > 0)
        {
            sections.Add($"## Questions to settle\n\n{Bullets(brief.Questions.Select(OneLine))}");
        }

        sections.Add($"## Retro evidence\n\n{Evidence(evidence)} They are quoted under Why this exists.");
        return string.Join("\n\n", sections);
    }

    private static string Option(RetroActionOption option, int index)
        => $"{index + 1}. **{OneLine(option.Name)}{(option.Recommended ? " (recommended)" : string.Empty)}.** {OneLine(option.Description)}";

    private static string Evidence(RetroEvidence evidence)
    {
        var points = Counted(evidence.Points, "point");
        var from = evidence.Items.Count == 0 ? points : $"{points} from {Counted(evidence.Items.Count, "item")}";
        return $"{from}, logged {Day(evidence.FirstLogged)} to {Day(evidence.LastLogged)}.";
    }

    private static string Counted(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private static string Day(DateTimeOffset? logged) => logged!.Value.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Bullets(IEnumerable<string> entries) => string.Join('\n', entries.Select(entry => $"- {entry}"));

    // One entry of a list stays one list item: its line breaks, and the space around them, become one space.
    private static string OneLine(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
