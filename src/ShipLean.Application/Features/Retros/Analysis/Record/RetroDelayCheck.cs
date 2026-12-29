using System.Text.Json;
using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Retros.Decide;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.Application.Features.Retros.Analysis.Record;

// Holds what an analysis says about delays against what IFeatureDelays finds now. A preview (strict) refuses what doesn't fit. An apply refuses none of it, because
// its preview passed: a delay that appeared or went since gets a warning. The pairs it returns are the delays that are both found and answered.
[RegisterPerRequest]
internal sealed class RetroDelayCheck(IFeatureDelays featureDelays, DecideScopeReader actions, NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyList<Answered>> CheckAsync(
        Guid projectId, RecordRetroAnalysisRequest request, bool strict, List<string> warnings, CancellationToken cancellationToken)
    {
        if (request.Scope.SprintId is null && request.Scope.FeatureId is null)
        {
            return request.Delays.Count == 0 ? [] : throw ApiException.Validation("A date range takes no delays.", "delays");
        }

        var found = await FoundAsync(projectId, request.Scope, cancellationToken);
        var answered = new List<Answered>();
        for (var index = 0; index < request.Delays.Count; index++)
        {
            var said = request.Delays[index];
            var delay = found.FirstOrDefault(candidate => candidate.FeatureId == said.FeatureId && candidate.Kind == said.Kind);
            if (delay is not null)
            {
                answered.Add(new Answered(delay, said));
                continue;
            }

            var name = $"{await KeyAsync(said.FeatureId, cancellationToken)} {Name(said.Kind)}";
            if (strict)
            {
                throw ApiException.Validation($"There is no delay {name} in this scope.", $"delays[{index}]");
            }

            warnings.Add($"The delay {name} is no longer there, so what you said about it was not stored.");
        }

        var leftOut = found.Where(delay => !answered.Exists(pair => ReferenceEquals(pair.Found, delay))).Select(delay => $"{delay.FeatureKey} {Name(delay.Kind)}").ToList();
        if (leftOut.Count > 0 && strict)
        {
            throw ApiException.Validation($"delays leaves out {string.Join(", ", leftOut)}. Send every delay the export listed, with a cause or without one.", "delays");
        }

        warnings.AddRange(leftOut.Select(name => $"The delay {name} is new since the preview, so this analysis does not cover it."));
        if (strict)
        {
            await RequireActionsAsync(projectId, request, cancellationToken);
        }

        return answered;
    }

    // A cause that has come up before needs an action item, and an action named must be one. Before means in this run, or in an earlier analysis for another Feature
    // or kind: the same delay analysed again is not a repeat.
    private async Task RequireActionsAsync(Guid projectId, RecordRetroAnalysisRequest request, CancellationToken cancellationToken)
    {
        var refs = request.Delays.Select(delay => delay.CauseRef).OfType<string>().ToList();
        var earlier = refs.Count == 0 ? [] : await EarlierAsync(projectId, refs, cancellationToken);
        for (var index = 0; index < request.Delays.Count; index++)
        {
            var said = request.Delays[index];
            if (said.ActionId is { } actionId)
            {
                _ = await actions.LiveActionAsync(request.ActionsProjectId ?? projectId, actionId, cancellationToken)
                    ?? throw ApiException.Validation("That is not a live action item.", $"delays[{index}].action");
            }
            else if (said.CauseRef is { } causeRef && (refs.Count(other => other == causeRef) > 1
                     || earlier.Any(row => row.CauseRef == causeRef && (row.FeatureId != said.FeatureId || row.Kind != Name(said.Kind)))))
            {
                throw ApiException.Validation(
                    $"The cause \"{causeRef}\" has come up more than once, so this delay needs action. Make the action item with capture_work, or reuse the action in previous_causes if it is in the project that gets the action items.",
                    $"delays[{index}].action");
            }
        }
    }

    private async Task<List<FeatureDelay>> FoundAsync(Guid projectId, DecideScope scope, CancellationToken cancellationToken)
    {
        var features = scope.SprintId is { } sprintId
            ? await featureDelays.ForSprintAsync(projectId, sprintId, cancellationToken)
            : await featureDelays.ForFeaturesAsync(projectId, [scope.FeatureId!.Value], cancellationToken);
        return [.. features.SelectMany(feature => feature.Delays)];
    }

    private async Task<List<EarlierCause>> EarlierAsync(Guid projectId, List<string> refs, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var earlier = await connection.QueryAsync<EarlierCause>(
            new CommandDefinition(
                """
                SELECT d.cause_ref AS CauseRef, d.feature_id AS FeatureId, d.kind FROM retro_analysis_delay d JOIN retro_analysis a ON a.id = d.analysis_id
                WHERE a.project_id = @projectId AND a.archived_at IS NULL AND d.cause_ref = ANY(@refs)
                """,
                new { projectId, refs = refs.ToArray() },
                cancellationToken: cancellationToken));
        return [.. earlier];
    }

    private async Task<string> KeyAsync(Guid featureId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<string>(
            new CommandDefinition("SELECT key FROM work_item WHERE id = @featureId", new { featureId }, cancellationToken: cancellationToken));
    }

    private static string Name(FeatureDelayKind kind) => JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());

    // A delay ShipLean found and what the analysis says about it.
    internal sealed record Answered(FeatureDelay Found, RetroAnalysisDelay Said);

    private sealed record EarlierCause(string CauseRef, Guid FeatureId, string Kind);
}
