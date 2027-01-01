using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Demos.Data;

// Reads a Feature description's "## Why" section (K7). The section runs from the heading to the next "## " heading or the end;
// headings inside a code fence don't count, either as the start or as the end. The measure is the Feature's Measure field when it is
// set. Without one it is the text after "**Measure" in that section: its line and the lines that continue it, up to a blank line or
// the next bullet or heading. It is no measure when it was never decided: "(to confirm)" in its label or text, or a sentence the
// field itself would refuse as a placeholder. The "**Measure" lines are taken out of the why, so the measure is said once and a
// placeholder never reaches the agent.
public static partial class DemoWhy
{
    // measureJson is work_item.measure as it is stored.
    public static DemoWhyParts Extract(string? description, string? measureJson = null)
    {
        var section = Section(description ?? string.Empty);
        var stored = measureJson is null ? null : FeatureMeasureText.Line(JsonSerializer.Deserialize<FeatureMeasure>(measureJson, PersistedJson.Options)!);
        return section is null ? new DemoWhyParts(null, stored) : new DemoWhyParts(WithoutMeasure(section), stored ?? Measure(section));
    }

    private static string? Section(string description)
    {
        var lines = description.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var inFence = false;
        var inWhy = false;
        var body = new StringBuilder();
        var found = false;
        foreach (var line in lines)
        {
            if (FenceLine().IsMatch(line))
            {
                inFence = !inFence;
            }
            else if (!inFence && SectionHeading().IsMatch(line))
            {
                if (inWhy)
                {
                    break;
                }
                inWhy = WhyHeading().IsMatch(line);
                found |= inWhy;
                continue;
            }
            if (inWhy)
            {
                body.Append(line).Append('\n');
            }
        }
        // Only blank lines go from the start: the first line's indent says what is under it.
        var text = body.ToString().TrimEnd();
        return found && text.Length > 0 ? LeadingBlankLines().Replace(text, string.Empty) : null;
    }

    private static string? Measure(string section)
    {
        var lines = section.Split('\n');
        var inFence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (FenceLine().IsMatch(lines[i]))
            {
                inFence = !inFence;
                continue;
            }
            var match = inFence ? Match.Empty : MeasureStart().Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }
            var rest = new StringBuilder();
            for (var next = i + 1; next < lines.Length && IsContinuation(lines[next]); next++)
            {
                rest.Append(' ').Append(lines[next].Trim());
            }
            var measure = $"{match.Groups["text"].Value.Trim()}{rest}".Trim();
            return IsDecided(match.Groups["label"].Value, measure) ? measure : null;
        }
        return null;
    }

    private static bool IsDecided(string label, string measure)
        => measure.Length > 0 && !ToConfirmNote().IsMatch(label) && !ToConfirmNote().IsMatch(measure)
            && !SentenceEnd().Split(measure).Any(sentence => FeatureFieldRules.IsPlaceholder(sentence.Trim('*', '_', '`', ' ')));

    // The section without its measures: each "**Measure", the lines that continue it and any indented further than it. What stands
    // before it on the same line stays.
    private static string? WithoutMeasure(string section)
    {
        var kept = new StringBuilder();
        var inFence = false;
        int? measureIndent = null;
        var afterBlank = false;
        foreach (var line in section.Split('\n'))
        {
            if (line.Trim().Length == 0)
            {
                afterBlank = true;
                kept.Append('\n');
                continue;
            }
            if (measureIndent is { } indent && (Indent(line) > indent || (!afterBlank && IsContinuation(line))))
            {
                continue;
            }
            measureIndent = null;
            if (FenceLine().IsMatch(line))
            {
                inFence = !inFence;
            }
            else if (!inFence && MeasureStart().Match(line) is { Success: true } measure)
            {
                measureIndent = Indent(line);
                afterBlank = false;
                var before = line[..measure.Index].TrimEnd();
                if (!BulletAlone().IsMatch(before))
                {
                    kept.Append(before).Append('\n');
                }
                continue;
            }
            kept.Append(line).Append('\n');
        }
        var text = kept.ToString().Trim();
        return text.Length > 0 ? text : null;
    }

    private static int Indent(string line) => line.Length - line.TrimStart().Length;

    private static bool IsContinuation(string line)
        => line.Trim().Length > 0 && !BulletOrBold().IsMatch(line) && !FenceLine().IsMatch(line);

    [GeneratedRegex(@"^\s{0,3}(```|~~~)")]
    private static partial Regex FenceLine();

    [GeneratedRegex(@"^## ")]
    private static partial Regex SectionHeading();

    [GeneratedRegex(@"^##\s+Why\s*#*\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex WhyHeading();

    [GeneratedRegex(@"\A(?:[^\S\n]*\n)+")]
    private static partial Regex LeadingBlankLines();

    [GeneratedRegex(@"\(\s*(?:to\s+confirm|to\s+be\s+confirmed|tbc|tbd)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ToConfirmNote();

    [GeneratedRegex(@"(?<=[.;!?])\s+")]
    private static partial Regex SentenceEnd();

    // A label: "**Measure:**", "**Measure (to confirm):**" or "**Measure**:" anywhere on the line, and a bare "**Measure**" only where
    // a line or a bullet starts, so "We can't **measure** this" is not one.
    [GeneratedRegex(@"(?:\*\*Measure\b(?<label>[^*:]*)(?::\s*\*\*|\*\*\s*:)|(?<=^\s*(?:[-*+]\s+|\d+\.\s+)?)\*\*Measure\b(?<label>\s*(?:\([^)*]*\)\s*)?)\*\*)(?<text>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex MeasureStart();

    [GeneratedRegex(@"^\s*(?:[-*+]|\d+\.)?$")]
    private static partial Regex BulletAlone();

    [GeneratedRegex(@"^\s*([-*+]\s|\*\*|\d+\.\s|#{1,6}\s)")]
    private static partial Regex BulletOrBold();
}
