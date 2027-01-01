using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Retros.Decide;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.Application.Features.Retros.Analysis.Record;

// record_retro_analysis (C2). Preview validates, derives the funnel and evidence from the database, ranks, and asks the decide planner what the actions would do; it writes nothing.
// Apply does the same, runs the actions through the planner (each creates its own work item, so this is not one transaction with the analysis), then stores the analysis in one
// transaction. A point decided since the preview is skipped by the planner and the analysis is still stored. Between the two, each new action item gets its pick-one question and
// each extended one its comment. Those and the store ignore cancellation: a retry finds the points decided, so an item left without its question would never get one.
// A sprint's unexplained delays are asked about before the store, which keeps each question's id; after it, the sprint's or Feature's demo that waits for the analysis is released.
internal sealed class RetroAnalysisWriter(
    DecideScopeReader scopeReader, RetroAnalysisReads reads, RetroAnalysisStore store, IRetroDecidePlanner planner,
    IQuestionWrites questions, ICommentStore comments, RetroDelayCheck delayCheck, IDelayQuestions delayQuestions, ISprintDemoGate demoGate,
    IFeatureDemoGate featureDemoGate,
    ILogger<RetroAnalysisWriter> logger) : IRetroAnalysisWriter
{
    private const int MaxListedPoints = 20;

    public async Task<RetroAnalysisOutcome> PreviewAsync(Guid projectId, RecordRetroAnalysisRequest request, CancellationToken cancellationToken)
    {
        var run = await PrepareAsync(projectId, request, strict: true, cancellationToken);
        var outcome = run.Plan.Actions.Count == 0 ? null : await planner.PreviewAsync(projectId, run.Plan, cancellationToken);
        var create = outcome?.WouldCreate ?? [];
        var add = outcome?.WouldAdd ?? [];
        return new RetroAnalysisOutcome(
            Funnel(run, create.Count, add.Count), Views(run.Ranked), create, add, outcome?.Skipped ?? [], run.Warnings, null, [], Counts(run.Delays), null);
    }

    public async Task<RetroAnalysisOutcome> ApplyAsync(Guid projectId, RecordRetroAnalysisRequest request, RetroActor actor, CancellationToken cancellationToken)
    {
        var run = await PrepareAsync(projectId, request, strict: false, cancellationToken);
        var applied = run.Plan.Actions.Count == 0 ? null : await planner.ApplyWithResultsAsync(projectId, run.Plan, actor, cancellationToken);
        var created = applied?.Outcome.Created ?? [];
        var actionByPattern = await ActionIdsAsync(request.ActionsProjectId ?? projectId, run, applied?.Actions ?? [], CancellationToken.None);
        await AskAndCommentAsync(run, applied?.Actions ?? [], actionByPattern);

        var newActions = applied?.Actions.Count(action => action.Created) ?? 0;
        var addedTo = applied?.Actions.Count(action => action.Key is not null && !action.Created) ?? 0;
        var funnel = Funnel(run, newActions, addedTo);

        var asked = await AskAboutDelaysAsync(projectId, actor, run);

        Guid analysisId;
        try
        {
            analysisId = await store.StoreAsync(projectId, request, actor, run.Ranked, actionByPattern, funnel, run.Delays, asked, CancellationToken.None);
        }
        catch (NpgsqlException exception) when (created.Count > 0)
        {
            logger.LogError(exception, "Storing the retro analysis failed after {Count} action items were created.", created.Count);
            throw ApiException.Conflict($"The analysis could not be stored. These action items were already created: {string.Join(", ", created)}. {exception.Message}");
        }

        if (request.Scope.SprintId is { } sprintId)
        {
            await demoGate.ReleaseAsync(projectId, sprintId, CancellationToken.None);
        }

        if (request.Scope.FeatureId is { } featureId)
        {
            await featureDemoGate.ReleaseAsync(projectId, featureId, CancellationToken.None);
        }

        return new RetroAnalysisOutcome(
            funnel, Views(run.Ranked), applied?.Outcome.WouldCreate ?? [], applied?.Outcome.WouldAdd ?? [], applied?.Outcome.Skipped ?? [], run.Warnings, analysisId, created,
            Counts(run.Delays), asked?.ItemKey);
    }

    private async Task<Run> PrepareAsync(Guid projectId, RecordRetroAnalysisRequest request, bool strict, CancellationToken cancellationToken)
    {
        var all = await scopeReader.PointsAsync(projectId, request.Scope, cancellationToken);
        var candidates = all.Values.Where(point => point.Category == RetroCategory.WentWell || point.Undecided).Select(point => point.Id).ToList();
        var covered = request.ExcludeCovered && candidates.Count > 0 ? await reads.CoveredAsync(projectId, candidates, cancellationToken) : [];
        var inScope = candidates.Where(id => !covered.Contains(id)).ToHashSet();

        await ValidateAsync(projectId, request, all, strict ? inScope : null, cancellationToken);

        var evidence = new Dictionary<string, RetroEvidence>(StringComparer.Ordinal);
        foreach (var pattern in request.Patterns)
        {
            evidence[pattern.Ref] = await reads.EvidenceAsync(pattern.PointIds, cancellationToken);
        }

        var ranked = RetroAnalysisRanking.RankPatterns(request, evidence);
        var warnings = new List<string>();
        var sent = request.Points.Select(point => point.Id).ToHashSet();
        var missing = candidates.Where(id => inScope.Contains(id) && !sent.Contains(id)).ToList();
        if (missing.Count > 0)
        {
            var listed = string.Join(", ", missing.Take(MaxListedPoints));
            warnings.Add($"{missing.Count} in-scope points were not in the run: {listed}{(missing.Count > MaxListedPoints ? ", and more" : string.Empty)}.");
        }

        var actions = new List<DecidePlanAction>();
        var refs = new List<string>();
        foreach (var entry in ranked.Where(entry => entry.Pattern.Kind == RetroPatternKind.Problem && entry.Action is not null))
        {
            var points = entry.Pattern.PointIds.Where(id => all[id].Category != RetroCategory.WentWell).ToList();
            if (points.Count == 0)
            {
                warnings.Add($"Pattern \"{entry.Pattern.Ref}\" has no points that need a decision, so it makes no action item.");
                continue;
            }

            var top = entry.Action!.Fix;
            actions.Add(new DecidePlanAction(top.Title, top.FixType, points, null, top.Existing) { Body = await BodyAsync(request, top, entry, points, cancellationToken) });
            refs.Add(entry.Pattern.Ref);
        }

        var delays = await delayCheck.CheckAsync(projectId, request, strict, warnings, cancellationToken);
        var plan = new DecidePlan(request.Scope, actions, [], [], []) { ActionsProjectId = request.ActionsProjectId };
        return new Run(request, inScope.Count, ranked, warnings, plan, refs, delays);
    }

    // The text of the fix's action item (C3). The evidence is of the points the item gets, which leaves out any the pattern holds that need no decision.
    private async Task<RetroActionBody> BodyAsync(
        RecordRetroAnalysisRequest request, RetroAnalysisFix fix, RetroAnalysisRanking.RankedPattern entry, List<Guid> points, CancellationToken cancellationToken)
    {
        var brief = fix.Brief ?? throw ApiException.Validation(
            "The fix that makes or extends an action item needs problem, examples, options and acceptance_criteria.",
            $"fixes[{request.Fixes.Index().First(sent => ReferenceEquals(sent.Item, fix)).Index}].problem");
        var evidence = points.Count == entry.Pattern.PointIds.Count ? entry.Evidence : await reads.EvidenceAsync(points, cancellationToken);
        var sources = await reads.PointLabelsAsync([.. brief.Examples.Select(example => example.Point)], cancellationToken);
        return RetroActionBodyComposer.Compose(brief, fix, evidence, sources);
    }

    // The action items exist by now, so a question or comment that can't be written is a warning, not a failure. An action the planner skipped has no key and gets neither.
    private async Task AskAndCommentAsync(Run run, IReadOnlyList<DecideActionResult> results, IReadOnlyDictionary<string, Guid> actionByPattern)
    {
        for (var index = 0; index < results.Count; index++)
        {
            if (results[index].Key is not { } key)
            {
                continue;
            }

            var id = actionByPattern[run.ActionPatterns[index]];
            var body = run.Plan.Actions[index].Body!;
            var created = results[index].Created;
            try
            {
                if (created)
                {
                    await questions.AskAsync(id, body.Question, body.Options, CancellationToken.None);
                }
                else
                {
                    await comments.AddAsync(id, new CommentCreate(body.Comment), CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The {Text} of {Key} from a retro analysis could not be added.", created ? "question" : "comment", key);
                run.Warnings.Add(created ? $"{key} was created, but its question could not be added." : $"Evidence was added to {key}, but its comment could not be added.");
            }
        }
    }

    // Only a sprint's closer is asked. The action items exist by now, so as above a question that can't be written is a warning.
    private async Task<DelayQuestionsAsked?> AskAboutDelaysAsync(Guid projectId, RetroActor actor, Run run)
    {
        if (run.Request.Scope.SprintId is not { } sprintId)
        {
            return null;
        }

        var unexplained = run.Delays.Where(delay => delay.Said.Cause is null).Select(delay => delay.Found).ToList();
        try
        {
            return await delayQuestions.AskAsync(projectId, sprintId, actor.UserId, unexplained, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The questions about {Count} unexplained delays could not be asked.", unexplained.Count);
            run.Warnings.Add("The questions about the unexplained delays could not be asked.");
            return null;
        }
    }

    private static RetroDelayCounts Counts(IReadOnlyList<RetroDelayCheck.Answered> delays)
    {
        var explained = delays.Count(delay => delay.Said.Cause is not null);
        return new RetroDelayCounts(delays.Count, explained, delays.Count - explained);
    }

    // The checks that need the database. A preview wants every point in scope and undecided (or went-well); an apply only wants them to exist in the scope, because a point
    // decided since the preview is skipped by the planner, not refused.
    private async Task ValidateAsync(
        Guid projectId, RecordRetroAnalysisRequest request, IReadOnlyDictionary<Guid, DecideScopePoint> all, HashSet<Guid>? mustBeInScope, CancellationToken cancellationToken)
    {
        for (var index = 0; index < request.Points.Count; index++)
        {
            var point = request.Points[index];
            if (!all.ContainsKey(point.Id) || (mustBeInScope is not null && !mustBeInScope.Contains(point.Id)))
            {
                throw ApiException.Validation($"Point {point.Id} is not in the scope you gave, or it is already decided or covered by an earlier analysis.", $"points[{index}].id");
            }

            if (point.FoldedInto is { } target && !all.ContainsKey(target))
            {
                throw ApiException.Validation($"Point {target} is not in the scope you gave.", $"points[{index}].folded_into");
            }
        }

        var continues = request.Patterns.Select(pattern => pattern.Continues).OfType<Guid>().Distinct().ToList();
        if (continues.Count == 0)
        {
            return;
        }

        var found = await reads.ContinuablePatternsAsync(projectId, request.EmbeddingModel, continues, cancellationToken);
        for (var index = 0; index < request.Patterns.Count; index++)
        {
            if (request.Patterns[index].Continues is { } earlier && !found.Contains(earlier))
            {
                throw ApiException.Validation($"{earlier} is not a pattern of this project made with the embedding model {request.EmbeddingModel}.", $"patterns[{index}].continues");
            }
        }
    }

    // The work item id of each pattern's action item: the key the planner created or added to, looked up once.
    private async Task<IReadOnlyDictionary<string, Guid>> ActionIdsAsync(Guid projectId, Run run, IReadOnlyList<DecideActionResult> results, CancellationToken cancellationToken)
    {
        var keys = results.Select(result => result.Key).OfType<string>().Distinct().ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<string, Guid>();
        }

        var ids = await reads.WorkItemIdsAsync(projectId, keys, cancellationToken);
        var byPattern = new Dictionary<string, Guid>(StringComparer.Ordinal);
        for (var index = 0; index < results.Count; index++)
        {
            if (results[index].Key is { } key && ids.TryGetValue(key, out var id))
            {
                byPattern[run.ActionPatterns[index]] = id;
            }
        }

        return byPattern;
    }

    private static List<RetroRankedPattern> Views(IReadOnlyList<RetroAnalysisRanking.RankedPattern> ranked)
        => [.. ranked.Select(entry => new RetroRankedPattern(entry.Pattern.Ref, entry.Pattern.Kind, entry.Pattern.Title, entry.Rank, entry.Pattern.Continues, entry.Evidence))];

    private static RetroFunnel Funnel(Run run, int actionsNew, int actionsAdded)
    {
        var points = run.Request.Points;
        int Count(RetroPointOutcome outcome) => points.Count(point => point.Outcome == outcome);
        var clustered = Count(RetroPointOutcome.Clustered);
        var unclustered = Count(RetroPointOutcome.Unclustered);
        var generic = clustered + unclustered;
        var fixes = run.Request.Fixes;
        return new RetroFunnel(
            run.PointsIn, Count(RetroPointOutcome.Noise), Count(RetroPointOutcome.Folded), Count(RetroPointOutcome.OneOff), generic, clustered,
            generic == 0 ? 0 : Math.Round(clustered * 100.0 / generic, 1), unclustered,
            run.Request.Patterns.Count(pattern => pattern.Kind == RetroPatternKind.Problem), run.Request.Patterns.Count(pattern => pattern.Kind == RetroPatternKind.WentWell),
            fixes.Count, fixes.Count(fix => fix.Enforcement == RetroEnforcement.Fully), fixes.Count(fix => fix.Enforcement == RetroEnforcement.Partly),
            fixes.Count(fix => fix.Enforcement == RetroEnforcement.Discarded), actionsNew, actionsAdded);
    }

    // ActionPatterns[i] is the ref of the pattern whose action is Plan.Actions[i].
    private sealed record Run(
        RecordRetroAnalysisRequest Request, int PointsIn, IReadOnlyList<RetroAnalysisRanking.RankedPattern> Ranked, List<string> Warnings, DecidePlan Plan, IReadOnlyList<string> ActionPatterns,
        IReadOnlyList<RetroDelayCheck.Answered> Delays);
}
