using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Planning.Lessons;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.Contracts.Sprints;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

// Writes back an aggregate retro analysis. Without `plan` it previews and returns a plan that seals a digest of the arguments, as capture_plan does; with the plan and the same
// arguments (or the same payload) it applies. Applying needs shiplean:plan; a preview needs only shiplean:read.
[McpServerToolType]
internal sealed class RecordRetroAnalysisTool(
    ItemResolver items, ProjectResolver projects, SprintResolver sprints, IProjectAccess access, CaptureSupport support, FeatureKind features, PlanEnvelope envelope,
    IRetroAnalysisWriter writer, ICurrentUser user, ICurrentAgent agent, ISprintsGate gate)
{
    private const string PlanKind = "record_retro_analysis";
    private const string ArgumentsChanged = "The arguments changed since the preview. Send the same arguments as the preview, or preview again.";

    [McpServerTool(Name = "record_retro_analysis"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read), McpPayload]
    [Description("Record an aggregate retro analysis: the points you looked at and what you decided about each, the patterns you clustered them into, the fixes you proposed for each problem pattern with how much of each is already enforced, and your report. Give the same scope you exported. ShipLean derives the funnel and each pattern's evidence from its own data, ranks the patterns, and makes one action item per problem pattern from its top-ranked fix (fix, structure, analyzer, test, then skill or guide); the pattern's other fixes are stored against the same action. A fix that is fully enforced or discarded makes no action. Without `plan` it only previews and returns a plan; call again with the same arguments, or the same payload, and that plan to apply exactly it; changed arguments are refused. When the arguments are large, upload them with create_payload_upload and pass payload. Action items go to actions_project, the scope's project unless you name another, and `existing` is looked up there. For the fix that makes or extends one, also send problem, examples, options, questions and acceptance_criteria. For a sprint or a Feature, send delays: one for every delay the export listed, with its cause, or with only feature and kind when the evidence doesn't show why. Applying a sprint's analysis asks about the unexplained ones. planning_guide with part retro_analysis holds the method.")]
    public async Task<CallToolResult> RecordRetroAnalysis(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("Scope: a Feature's key. Its own retro plus its stories' and bugs'.")] string? feature = null,
        [Description("Scope: current, next or a sprint name. Refused with sprints_disabled in a project with sprints off, unless that sprint's demo waits for its analysis.")] string? sprint = null,
        [Description("Scope: the first day of a date range (yyyy-MM-dd, UTC, inclusive). Give with `to`.")] string? from = null,
        [Description("Scope: the last day of a date range (yyyy-MM-dd, UTC, inclusive). Give with `from`.")] string? to = null,
        [Description("The covered rule you exported with, so the funnel counts the same points. Default true.")] bool? exclude_covered = null,
        [Description("The name of the embedding model you clustered with. A later run with the same model can continue these patterns.")] string? embedding_model = null,
        [Description("The name of the model that rewrote the points, if you want it recorded.")] string? rewrite_model = null,
        [Description("Every point you looked at, each with its outcome.")] IReadOnlyList<RetroAnalysisPointInput>? points = null,
        [Description("The patterns you found, problem or wentWell. Every clustered point is in exactly one.")] IReadOnlyList<RetroAnalysisPatternInput>? patterns = null,
        [Description("The fixes you propose, each for a problem pattern, with how much of it is already enforced.")] IReadOnlyList<RetroAnalysisFixInput>? fixes = null,
        [Description("The summary report, in Markdown, at most 200 KB.")] string? report_markdown = null,
        [Description("The key of the project whose backlog gets the action items. Default: the scope's project.")] string? actions_project = null,
        [Description("The plan a preview returned. Send it with the same arguments as the preview to apply exactly what was previewed; changed arguments are refused.")] string? plan = null,
        [Description("What you found about each big delay of a sprint or Feature scope.")] IReadOnlyList<RetroAnalysisDelayInput>? delays = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        var actionsProject = string.IsNullOrWhiteSpace(actions_project) ? null : await projects.ResolveAsync(actions_project, forWrite: true, cancellationToken);
        if (actionsProject is not null)
        {
            await access.RequireAsync(actionsProject.Id, ProjectRole.Member, cancellationToken);
        }

        var actionsKey = actionsProject?.Key ?? resolved.Key;
        var openUrl = McpOpenUrls.Retros(await support.BaseUrlAsync(cancellationToken), resolved.Key);

        var input = new RecordRetroAnalysisInput
        {
            Feature = feature, Sprint = sprint, From = from, To = to, ExcludeCovered = exclude_covered, EmbeddingModel = embedding_model, RewriteModel = rewrite_model,
            Points = points, Patterns = patterns, Fixes = fixes, ReportMarkdown = report_markdown, ActionsProject = actions_project, Delays = delays,
        };
        var sealedPlan = plan is null ? null : envelope.Open<RetroAnalysisSeal>(PlanKind, plan, resolved.Id);
        var scope = await RetroScopeArgs.RequireOneAsync(items, sprints, gate, features, resolved.Id, feature, sprint, from, to, cancellationToken);
        var existing = new List<Guid?>();
        for (var index = 0; index < (fixes?.Count ?? 0); index++)
        {
            var key = fixes![index]?.Existing;
            existing.Add(string.IsNullOrWhiteSpace(key) ? null : (await items.ResolveAsync(key, ProjectRole.Member, actionsProject?.Id ?? resolved.Id, $"fixes[{index}].existing", cancellationToken)).Id);
        }

        var delayFeatures = new List<Guid?>();
        var delayActions = new List<Guid?>();
        for (var index = 0; index < (delays?.Count ?? 0); index++)
        {
            var featureKey = delays![index]?.Feature;
            var actionKey = delays[index]?.Action;
            delayFeatures.Add(string.IsNullOrWhiteSpace(featureKey) ? null : (await items.ResolveAsync(featureKey, ProjectRole.Member, resolved.Id, $"delays[{index}].feature", cancellationToken)).Id);
            delayActions.Add(string.IsNullOrWhiteSpace(actionKey) ? null : (await items.ResolveAsync(actionKey, ProjectRole.Member, actionsProject?.Id ?? resolved.Id, $"delays[{index}].action", cancellationToken)).Id);
        }

        var request = RecordRetroAnalysisParser.Parse(input, scope, existing, delayFeatures, delayActions) with { ActionsProjectId = actionsProject?.Id };
        var digest = RetroAnalysisDigest.Of(input);

        if (sealedPlan is not null)
        {
            if (sealedPlan.Digest != digest)
            {
                throw ApiException.Validation(ArgumentsChanged, "plan");
            }

            var applied = await writer.ApplyAsync(resolved.Id, request, new RetroActor(user.Id, AgentStamp.Of(agent)), cancellationToken);
            return PlanningReply.Of(
                Result(resolved.Key, actionsKey, openUrl, true, applied, null, null),
                $"Applied: analysis {applied.AnalysisId}, {applied.Funnel.ActionsNew} action items created, {applied.Funnel.ActionsAdded} added to, {applied.Skipped.Count} points skipped.");
        }

        var outcome = await writer.PreviewAsync(resolved.Id, request, cancellationToken);
        var preview = Result(resolved.Key, actionsKey, openUrl, false, outcome, envelope.Seal(PlanKind, resolved.Id, new RetroAnalysisSeal(digest)), (int)PlanEnvelope.Lifetime.TotalMinutes);
        var asking = scope.SprintId is not null && outcome.Delays.Unexplained > 0
            ? $" Questions about unexplained delays: {outcome.Delays.Unexplained}, to the person who closed the sprint, or to you when nobody is recorded."
            : string.Empty;
        return PlanningReply.Of(
            preview,
            $"Preview: {outcome.Patterns.Count} patterns, {outcome.WouldCreate.Count} action items would be created, {outcome.WouldAdd.Count} added to, {outcome.Warnings.Count} warnings.{asking} Nothing was written; call record_retro_analysis again with the same arguments and the `plan` value from the JSON below to apply it.");
    }

    private static RecordRetroAnalysisResult Result(string project, string actionsProject, string openUrl, bool applied, RetroAnalysisOutcome outcome, string? plan, int? expiresInMinutes)
        => new(
            project, openUrl, applied, outcome.Funnel, outcome.Patterns,
            [.. outcome.WouldCreate.Select(CreateLine)],
            [.. outcome.WouldAdd.Select(line => new RecordRetroAnalysisAddLine(line.Existing, line.Covers, line.Body?.Comment))],
            [.. outcome.Skipped.Select(skip => new DecideSkippedLine(skip.Point, skip.Reason))],
            outcome.Warnings, outcome.AnalysisId, outcome.Created, plan, expiresInMinutes, actionsProject, outcome.Delays, outcome.QuestionsItem);

    private static RecordRetroAnalysisCreateLine CreateLine(DecideCreateLine line)
        => new(
            line.Title, line.FixType.ToString().ToLowerInvariant(), line.Theme, line.Covers,
            [.. line.PossibleDuplicates.Select(open => new DecideDuplicateLine(open.Key, open.Title, open.State))],
            line.Body?.Description, line.Body?.AcceptanceCriteria, line.Body is { } body ? new RecordRetroAnalysisQuestion(body.Question, body.Options) : null);
}
