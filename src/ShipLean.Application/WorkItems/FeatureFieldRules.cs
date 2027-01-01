using System.Text.RegularExpressions;
using ShipLean.Application.Plans;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.WorkItems;

// What a Feature's own fields must satisfy. The Postgres store and the in-memory fake both call it, so they refuse the same writes.
public static partial class FeatureFieldRules
{
    public const int GoalMaxLength = 1000;
    public const int StatusLineMaxLength = 500;
    public const int MeasureWhatMaxLength = 300;
    public const int MeasurePartMaxLength = 200;

    private const string Brackets = " ()[]{}<>";
    private const string EndPunctuation = ".,;:!?…";

    // Goal, status line, the verified stamp and health belong to a Feature; the status is one line.
    public static void Check(WorkItemTypeId type, string goal, string statusLine, DateTimeOffset? statusVerifiedAt, FeatureHealth? health)
    {
        if (type != WorkItemTypeId.Feature)
        {
            if (goal.Length > 0)
            {
                throw ApiException.Validation("Only a Feature has a goal.", "goal");
            }

            if (statusLine.Length > 0 || statusVerifiedAt is not null)
            {
                throw ApiException.Validation("Only a Feature has a status.", "statusLine");
            }

            if (health is not null)
            {
                throw ApiException.Validation("Only a Feature has a health.", "health");
            }

            return;
        }

        if (goal.Length > GoalMaxLength)
        {
            throw ApiException.Validation($"The goal can be at most {GoalMaxLength:N0} characters.", "goal");
        }

        if (statusLine.Length > StatusLineMaxLength || statusLine.AsSpan().ContainsAny('\r', '\n'))
        {
            throw ApiException.Validation($"The status is one line of at most {StatusLineMaxLength:N0} characters.", "statusLine");
        }
    }

    public static string? BranchOrNull(string? branch) => string.IsNullOrWhiteSpace(branch) ? null : branch.Trim();

    // Briefs put the branch in git commands, so it has to be a plain name.
    public static void CheckSharedBranch(WorkItemTypeId type, string? branch)
    {
        if (branch is null)
        {
            return;
        }

        if (type != WorkItemTypeId.Feature)
        {
            throw ApiException.Validation("Only a Feature has a shared branch.", "sharedBranch");
        }

        if (!GitBranchName.IsPlain(branch))
        {
            throw ApiException.Validation($"The shared branch is not a plain git branch name: {GitBranchName.Rule}.", "sharedBranch");
        }
    }

    // Trimmed. A part the request left out arrives as null whatever the type says; it becomes "", which CheckMeasure refuses.
    public static FeatureMeasure? MeasureOrNull(FeatureMeasure? measure)
    {
        if (measure is null)
        {
            return null;
        }

        var result = measure.Result is { } given ? given with { Value = Trimmed(given.Value) } : null;
        return new FeatureMeasure(Trimmed(measure.What), Trimmed(measure.Today), Trimmed(measure.Target), Trimmed(measure.By), Trimmed(measure.Source), result);
    }

    // A measure is decided when it is written: every part is there, and none of them puts the decision off.
    public static void CheckMeasure(WorkItemTypeId type, FeatureMeasure? measure)
    {
        if (measure is null)
        {
            return;
        }

        if (type != WorkItemTypeId.Feature)
        {
            throw ApiException.Validation("Only a Feature has a measure.", "measure");
        }

        CheckMeasurePart("what", measure.What, MeasureWhatMaxLength);
        CheckMeasurePart("today", measure.Today, MeasurePartMaxLength);
        CheckMeasurePart("target", measure.Target, MeasurePartMaxLength);
        CheckMeasurePart("by", measure.By, MeasurePartMaxLength);
        CheckMeasurePart("source", measure.Source, MeasurePartMaxLength);
        if (measure.Result is not { } result)
        {
            return;
        }

        CheckMeasurePart("result.value", result.Value, MeasurePartMaxLength);
        if (result.On == default)
        {
            throw MeasureError("result.on", "The measure's result needs the day it was read (on).");
        }
    }

    // path: where the part is in the measure's JSON. The error's field carries it, so a caller knows which part to fix.
    private static void CheckMeasurePart(string path, string text, int maxLength)
    {
        var part = path.Replace('.', ' ');
        if (text.Length == 0)
        {
            throw MeasureError(path, $"The measure needs its {part}.");
        }

        if (text.Length > maxLength || text.Any(BreaksTheLine))
        {
            throw MeasureError(path, $"The measure's {part} is one line of at most {maxLength:N0} characters.");
        }

        if (IsPlaceholder(text))
        {
            throw MeasureError(path, $"The measure's {part} can't be \"{text}\". Decide it now; the owner can change it later.");
        }
    }

    // The line and paragraph separators (U+2028, U+2029) are not control characters.
    private static bool BreaksTheLine(char c) => char.IsControl(c) || c is '\u2028' or '\u2029';

    // Whether a text puts the decision off instead of making it. The demo reads a description's measure by the same rule.
    public static bool IsPlaceholder(string text)
        => ToConfirm().IsMatch(text)
            || text.TrimStart([.. Brackets]).TrimEnd([.. Brackets, .. EndPunctuation]).ToUpperInvariant() is "TBC" or "TBD" or "UNKNOWN" or "N/A";

    private static string Trimmed(string? text) => text?.Trim() ?? "";

    private static ApiException MeasureError(string path, string message) => ApiException.Validation(message, $"measure.{path}");

    // "To confirm" puts the decision off only where a part starts or ends with it: "Time to confirm an order" is a real measure.
    [GeneratedRegex(@"^\W*to\s+confirm\b|\bto\s+confirm\W*$|\bto\s+be\s+confirmed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToConfirm();

    // The slug and start day a create asks for. Uniqueness is the store's: it needs the project's other Features.
    public static void CheckNew(WorkItemTypeId type, string? slug, DateOnly? startedOn)
    {
        if (type != WorkItemTypeId.Feature)
        {
            if (slug is not null)
            {
                throw ApiException.Validation("Only a Feature has a slug.", "slug");
            }

            if (startedOn is not null)
            {
                throw ApiException.Validation("Only a Feature has a start day.", "startedOn");
            }

            return;
        }

        if (slug is not null && !Slugs.IsValid(slug))
        {
            throw ApiException.Validation($"A slug is lower-case letters and digits joined by single hyphens, at most {Slugs.MaxLength} characters.", "slug");
        }
    }

    public static ApiException SlugTaken() => ApiException.SlugTaken("That slug is already used by another Feature in this project.");
}
