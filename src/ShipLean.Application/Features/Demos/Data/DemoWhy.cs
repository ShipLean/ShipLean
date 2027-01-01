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
// the next bullet; one that says "to confirm" or "to be confirmed" is no measure. The "**Measure" lines are taken out of the why,
// so the measure is said once and a placeholder never reaches the agent.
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
        var text = body.ToString().Trim();
        return found && text.Length > 0 ? text : null;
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
            return measure.Length > 0 && !NotDecided().IsMatch($"{match.Value}{rest}") ? measure : null;
        }
        return null;
    }

    // The section without its measures: each "**Measure" line, the lines that continue it and any indented further than it.
    private static string? WithoutMeasure(string section)
    {
        var kept = new StringBuilder();
        var inFence = false;
        int? measureIndent = null;
        foreach (var line in section.Split('\n'))
        {
            if (measureIndent is { } indent && (IsContinuation(line) || (Indent(line) > indent && line.Trim().Length > 0)))
            {
                continue;
            }
            measureIndent = null;
            if (FenceLine().IsMatch(line))
            {
                inFence = !inFence;
            }
            else if (!inFence && MeasureLine().IsMatch(line))
            {
                measureIndent = Indent(line);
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

    [GeneratedRegex(@"\*\*Measure\b", RegexOptions.IgnoreCase)]
    private static partial Regex MeasureLine();

    [GeneratedRegex(@"\bto\s+(be\s+)?confirm(ed)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotDecided();

    [GeneratedRegex(@"\*\*Measure(\s*\(to confirm\))?\s*(?::\s*\*\*|\*\*\s*:?)(?<text>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex MeasureStart();

    [GeneratedRegex(@"^\s*([-*+]\s|\*\*|\d+\.\s)")]
    private static partial Regex BulletOrBold();
}
