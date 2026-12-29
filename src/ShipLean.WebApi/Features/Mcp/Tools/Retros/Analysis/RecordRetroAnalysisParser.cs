using System.Text;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inbox;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

// Turns the arguments of record_retro_analysis into the request the writer takes, refusing what is wrong with the request itself, each naming its field. What needs the database
// (a point in scope and undecided, a pattern of this project) is the writer's to refuse. The schema marks most fields required, but the generator lists every string as nullable.
internal static class RecordRetroAnalysisParser
{
    public const int MaxReportBytes = 200 * 1024;

    private const int MaxOptionName = 120;

    public static RecordRetroAnalysisRequest Parse(
        RecordRetroAnalysisInput input, DecideScope scope, IReadOnlyList<Guid?> existing, IReadOnlyList<Guid?> delayFeatures, IReadOnlyList<Guid?> delayActions)
    {
        var embeddingModel = Required(input.EmbeddingModel, "embedding_model");
        var report = Required(input.ReportMarkdown, "report_markdown");
        if (Encoding.UTF8.GetByteCount(report) > MaxReportBytes)
        {
            throw ApiException.Validation("report_markdown is over 200 KB.", "report_markdown");
        }

        var points = Points(input.Points ?? throw ApiException.Validation("Pass points: every point you looked at. Or upload them with create_payload_upload and pass payload.", "points"));
        var patterns = Patterns(input.Patterns ?? [], points);
        var fixes = Fixes(input.Fixes ?? [], patterns, existing);
        for (var index = 0; index < points.Count; index++)
        {
            if (points[index].Outcome == RetroPointOutcome.Clustered && patterns.Count(pattern => pattern.PointIds.Contains(points[index].Id)) != 1)
            {
                throw ApiException.Validation("A clustered point is in exactly one pattern.", $"points[{index}].outcome");
            }
        }

        return new RecordRetroAnalysisRequest(scope, input.ExcludeCovered ?? true, embeddingModel, string.IsNullOrWhiteSpace(input.RewriteModel) ? null : input.RewriteModel.Trim(), points, patterns, fixes, report)
        {
            Delays = Delays(input.Delays ?? [], delayFeatures, delayActions),
        };
    }

    // A delay is answered by a whole cause or by none of its four parts.
    private static List<RetroAnalysisDelay> Delays(IReadOnlyList<RetroAnalysisDelayInput> inputs, IReadOnlyList<Guid?> features, IReadOnlyList<Guid?> actions)
    {
        var delays = new List<RetroAnalysisDelay>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i] ?? throw ApiException.Validation($"delays[{i}] is required.", $"delays[{i}]");
            var feature = features[i] ?? throw ApiException.Validation($"delays[{i}].feature is required.", $"delays[{i}].feature");
            var kind = Choice<FeatureDelayKind>(input.Kind, $"delays[{i}].kind", "waitingForMerge, betweenTasks or blocked");
            if (delays.Exists(earlier => earlier.FeatureId == feature && earlier.Kind == kind))
            {
                throw ApiException.Validation("A Feature and kind appear once.", $"delays[{i}].kind");
            }

            var explained = new[] { input.CauseRef, input.Cause, input.Evidence, input.ProposedChange }.Any(part => !string.IsNullOrWhiteSpace(part));
            delays.Add(new RetroAnalysisDelay(
                feature,
                kind,
                explained ? Slug(input.CauseRef, $"delays[{i}].cause_ref") : null,
                explained ? Required(input.Cause, $"delays[{i}].cause") : null,
                explained ? Required(input.Evidence, $"delays[{i}].evidence") : null,
                explained ? Required(input.ProposedChange, $"delays[{i}].proposed_change") : null,
                actions[i]));
        }

        return delays;
    }

    // Lower-cased, so that one cause written two ways still counts as the same one.
    private static string Slug(string? value, string field)
    {
        var slug = Required(value, field).ToLowerInvariant();
        return slug.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '-')
            ? slug
            : throw ApiException.Validation($"{field} is a short slug of letters, digits and hyphens, such as slow-review.", field);
    }

    private static List<RetroAnalysisPoint> Points(IReadOnlyList<RetroAnalysisPointInput> inputs)
    {
        var seen = new HashSet<Guid>();
        var points = new List<RetroAnalysisPoint>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i] ?? throw ApiException.Validation($"points[{i}] is required.", $"points[{i}]");
            var outcome = Choice<RetroPointOutcome>(input.Outcome, $"points[{i}].outcome", "noise, folded, oneOff, clustered or unclustered");
            if (!seen.Add(input.Id))
            {
                throw ApiException.Validation("A point appears once.", $"points[{i}].id");
            }

            if (outcome == RetroPointOutcome.Folded && input.FoldedInto is null)
            {
                throw ApiException.Validation("A folded point names the point it repeats in folded_into.", $"points[{i}].folded_into");
            }

            if (outcome is RetroPointOutcome.Clustered or RetroPointOutcome.Unclustered or RetroPointOutcome.OneOff && string.IsNullOrWhiteSpace(input.Generic))
            {
                throw ApiException.Validation("A clustered, unclustered or oneOff point carries its generic rewrite.", $"points[{i}].generic");
            }

            points.Add(new RetroAnalysisPoint(input.Id, outcome, input.FoldedInto, string.IsNullOrWhiteSpace(input.Generic) ? null : input.Generic));
        }

        return points;
    }

    private static List<RetroAnalysisPattern> Patterns(IReadOnlyList<RetroAnalysisPatternInput> inputs, List<RetroAnalysisPoint> points)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        var patterns = new List<RetroAnalysisPattern>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i] ?? throw ApiException.Validation($"patterns[{i}] is required.", $"patterns[{i}]");
            var reference = Required(input.Ref, $"patterns[{i}].ref");
            if (!refs.Add(reference))
            {
                throw ApiException.Validation($"The ref \"{reference}\" is used twice.", $"patterns[{i}].ref");
            }

            var kind = Choice<RetroPatternKind>(input.Kind, $"patterns[{i}].kind", "problem or wentWell");
            if (input.PointIds is not { Count: > 0 })
            {
                throw ApiException.Validation("Name at least one point.", $"patterns[{i}].point_ids");
            }

            foreach (var id in input.PointIds)
            {
                if (points.SingleOrDefault(point => point.Id == id)?.Outcome != RetroPointOutcome.Clustered)
                {
                    throw ApiException.Validation($"{id} is not a point of this run with outcome clustered.", $"patterns[{i}].point_ids");
                }

                if (patterns.Any(earlier => earlier.PointIds.Contains(id)) || input.PointIds.Count(other => other == id) > 1)
                {
                    throw ApiException.Validation($"{id} is already in another pattern.", $"patterns[{i}].point_ids");
                }
            }

            patterns.Add(new RetroAnalysisPattern(
                reference, kind, Required(input.Title, $"patterns[{i}].title"), Required(input.Lesson, $"patterns[{i}].lesson"), input.Asks ?? [], input.PointIds, input.Centroid, input.Continues));
        }

        return patterns;
    }

    private static List<RetroAnalysisFix> Fixes(IReadOnlyList<RetroAnalysisFixInput> inputs, List<RetroAnalysisPattern> patterns, IReadOnlyList<Guid?> existing)
    {
        var fixes = new List<RetroAnalysisFix>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i] ?? throw ApiException.Validation($"fixes[{i}] is required.", $"fixes[{i}]");
            var reference = Required(input.PatternRef, $"fixes[{i}].pattern_ref");
            var pattern = patterns.SingleOrDefault(candidate => candidate.Ref == reference);
            if (pattern?.Kind != RetroPatternKind.Problem)
            {
                throw ApiException.Validation($"\"{reference}\" is not a problem pattern of this run.", $"fixes[{i}].pattern_ref");
            }

            var fixType = Choice<RetroFixType>(input.FixType, $"fixes[{i}].fix_type", "fix, structure, analyzer, test, skill, guide, product or other");
            var enforcement = Choice<RetroEnforcement>(input.Enforcement, $"fixes[{i}].enforcement", "notCaught, partly, fully or discarded");
            if (enforcement is RetroEnforcement.Partly or RetroEnforcement.Fully && string.IsNullOrWhiteSpace(input.EnforcedBy))
            {
                throw ApiException.Validation("Say what already does it in enforced_by.", $"fixes[{i}].enforced_by");
            }

            fixes.Add(new RetroAnalysisFix(
                reference, Required(input.Title, $"fixes[{i}].title"), fixType, enforcement, string.IsNullOrWhiteSpace(input.EnforcedBy) ? null : input.EnforcedBy, Required(input.Reason, $"fixes[{i}].reason"), existing[i])
            {
                Brief = Brief(input, pattern, $"fixes[{i}]"),
            });
        }

        return fixes;
    }

    // The five fields of the action item's text; null when the fix sends none of them. A fix that sends any of them is checked for all, whether or not it makes the action item.
    // Which fix that is depends on the ranking, so refusing a fix that sends none is the writer's.
    private static RetroActionBrief? Brief(RetroAnalysisFixInput input, RetroAnalysisPattern pattern, string fix)
    {
        if (input is { Problem: null, Examples: null, Options: null, Questions: null, AcceptanceCriteria: null })
        {
            return null;
        }

        return new RetroActionBrief(
            Required(input.Problem, $"{fix}.problem"),
            Examples(input.Examples ?? [], pattern, $"{fix}.examples"),
            Options(input.Options ?? [], $"{fix}.options"),
            Entries(input.Questions ?? [], $"{fix}.questions"),
            input.AcceptanceCriteria is { Count: > 0 } criteria
                ? Entries(criteria, $"{fix}.acceptance_criteria")
                : throw ApiException.Validation("Give at least one acceptance criterion.", $"{fix}.acceptance_criteria"));
    }

    private static List<RetroActionExample> Examples(IReadOnlyList<RetroAnalysisExampleInput> inputs, RetroAnalysisPattern pattern, string field)
    {
        if (inputs.Count < 2)
        {
            throw ApiException.Validation("Give at least two examples.", field);
        }

        var examples = new List<RetroActionExample>();
        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input?.Text))
            {
                throw ApiException.Validation("Each example has a point and a text.", field);
            }

            if (!pattern.PointIds.Contains(input.Point))
            {
                throw ApiException.Validation($"{input.Point} is not a point of the pattern \"{pattern.Ref}\".", field);
            }

            examples.Add(new RetroActionExample(input.Point, input.Text));
        }

        return examples;
    }

    // The names become the answers of a pick-one question, one line each, so they are compared and measured that way.
    private static List<RetroActionOption> Options(IReadOnlyList<RetroAnalysisOptionInput> inputs, string field)
    {
        if (inputs.Count is < 2 or > InboxRules.MaxQuestionOptions)
        {
            throw ApiException.Validation($"Give two to {InboxRules.MaxQuestionOptions} options.", field);
        }

        var options = new List<RetroActionOption>();
        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input?.Name) || string.IsNullOrWhiteSpace(input.Description))
            {
                throw ApiException.Validation("Each option has a name and a description.", field);
            }

            var name = string.Join(' ', input.Name.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            if (name.Length > MaxOptionName)
            {
                throw ApiException.Validation($"An option name is at most {MaxOptionName} characters.", field);
            }

            options.Add(new RetroActionOption(name, input.Description, input.Recommended));
        }

        if (options.Select(option => option.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count)
        {
            throw ApiException.Validation("Each option has a different name.", field);
        }

        if (options.Count(option => option.Recommended) != 1)
        {
            throw ApiException.Validation("Exactly one option is recommended.", field);
        }

        return options;
    }

    private static List<string> Entries(IReadOnlyList<string> entries, string field)
        => entries.Any(string.IsNullOrWhiteSpace) ? throw ApiException.Validation("An entry can't be blank.", field) : [.. entries];

    private static string Required(string? value, string field)
        => string.IsNullOrWhiteSpace(value) ? throw ApiException.Validation($"{field} is required.", field) : value.Trim();

    private static T Choice<T>(string? value, string field, string choices)
        where T : struct, Enum
        => Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : throw ApiException.Validation($"{field} is {choices}.", field);
}
