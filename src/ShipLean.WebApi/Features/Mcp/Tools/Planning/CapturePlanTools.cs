using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Planning;
using ShipLean.WebApi.Features.Mcp.Planning.Capture;
using ShipLean.WebApi.Features.Mcp.Resolve;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

[McpServerToolType]
internal sealed class CapturePlanTools(
    ProjectResolver projects, IProjectAccess access, PlanEnvelope envelope, IAgentAddresses addresses,
    IPlanShapeRules rules, PlanCodeChecks codeChecks, CapturePlanTargets targets, CapturePlanWriter writer, CapturePlanClaims claims,
    ITokenEstimates estimates, IContextActuals actuals)
{
    private const string PlanKind = "capture_plan";
    private const string ArgumentsChanged = "The arguments changed since the preview. Send the same arguments as the preview, or preview again.";

    [McpServerTool(Name = "capture_plan"), McpScope(McpScopes.Write, PreviewScope = McpScopes.Read), McpPayload]
    [Description("Put a plan for several agents in the backlog: a feature (an existing one by key, or a new one) with its measure, its stories (one per lane of a wave) and their tasks (one per agent brief), with the shared branch, the common brief and the plan document attached to the feature. A call without a plan comes back as a preview and a plan, with any warnings about the plan's shape; call again with the same arguments and that plan to create exactly what was previewed in one go; changed arguments are refused. When the plan is already in a file or is over about 20 KB, upload it with create_payload_upload (curl -T) and pass payload instead of the arguments; the same payload serves the preview and the apply. Follow planning_guide when you write the plan.")]
    public async Task<CallToolResult> CapturePlan(
        [Description("The feature the plan lands under.")] CapturePlanFeature? feature = null,
        [Description("The git branch every agent of the plan pushes to.")] string? shared_branch = null,
        [Description("The brief every agent reads before its own, in Markdown.")] string? common_brief = null,
        [Description("The stories, one per lane of a wave, each with its tasks.")] IReadOnlyList<CapturePlanStory>? stories = null,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The whole plan document, in Markdown, attached to the feature.")] string? plan_markdown = null,
        [Description("The plan a preview returned. Send it with the same arguments as the preview to create exactly what was previewed; changed arguments are refused.")] string? plan = null,
        [Description("The repository the plan works in, as `git remote get-url origin` prints it. Needed when a brief quotes a file in a ```quote path=<repo path>``` block or a task lists owned_files: the preview checks each quote and owned file against the shared branch, or main before the branch exists. Not needed for mock-ups: they are attached to the Feature.")] string? repo = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        if (feature is null)
        {
            throw ApiException.Validation("Pass the feature: a key, or a title, goal and measure. Or upload it with create_payload_upload and pass payload.", "feature");
        }
        if (stories is null)
        {
            throw ApiException.Validation("Pass the stories: one per lane of a wave, each with its tasks. Or upload them with create_payload_upload and pass payload.", "stories");
        }
        if (shared_branch is null)
        {
            throw ApiException.Validation("Pass shared_branch, or upload it with create_payload_upload and pass payload.", "shared_branch");
        }
        if (common_brief is null)
        {
            throw ApiException.Validation("Pass common_brief, or upload it with create_payload_upload and pass payload.", "common_brief");
        }

        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        var openUrl = McpOpenUrls.Backlog(issuer, resolved.Key, "features");
        var input = new CapturePlanInput { Feature = feature, SharedBranch = shared_branch, CommonBrief = common_brief, PlanMarkdown = plan_markdown, Stories = stories, Repo = repo };

        if (plan is not null)
        {
            var sealedPlan = envelope.Open<CapturePlanSeal>(PlanKind, plan, resolved.Id);
            if (sealedPlan.Digest != CapturePlanDigest.Of(input))
            {
                throw ApiException.Validation(ArgumentsChanged, "plan");
            }

            CapturePlanApplied done;
            if (await claims.FindAsync(sealedPlan.PlanId, resolved.Id, cancellationToken) is { } claimed)
            {
                // Already applied (a retry, or a response that was lost): no second tree, the same plan back.
                done = sealedPlan.FeatureId is { } sealedFeature && sealedFeature != claimed
                    ? throw ApiException.Validation(ArgumentsChanged, "plan")
                    : await writer.FinishAsync(claimed, input, cancellationToken);
            }
            else
            {
                var existing = await targets.ResolveAsync(feature, resolved.Id, cancellationToken);
                if (sealedPlan.FeatureId != existing?.Id)
                {
                    throw ApiException.Validation(ArgumentsChanged, "plan");
                }

                // The Feature's measure can be cleared after the preview.
                ThrowOnErrors([.. MeasureMissing(feature, existing)]);
                done = await writer.ApplyAsync(sealedPlan.PlanId, resolved.Id, input, existing, cancellationToken);
            }

            var applied = new CapturePlanResult(resolved.Key, openUrl, true, done.Feature, done.Stories, done.Attachments);
            return PlanningReply.Of(applied, $"Created the plan under {done.Feature}: {done.Stories.Count} stories and {done.Stories.Sum(s => s.Tasks.Count)} tasks.");
        }

        var target = await targets.ResolveAsync(feature, resolved.Id, cancellationToken);
        IReadOnlyList<PlanFinding> findings = [.. rules.Check(input), .. MeasureMissing(feature, target)];
        var inTokens = await estimates.UnitAsync(resolved.Id, cancellationToken) == EstimateUnit.Tokens;
        if (inTokens)
        {
            // Points are left out in a token project, so nothing about their value matters, not even an error.
            findings = [.. findings.Where(f => !f.Field.EndsWith(".points", StringComparison.Ordinal))];
        }

        ThrowOnErrors(findings);
        if (inTokens)
        {
            // After the errors: a plan that passes them has no null story or task.
            findings = [.. findings, .. PointsLeftOut(input)];
        }

        findings = [.. findings, .. await codeChecks.CheckAsync(input, resolved.Id, target, cancellationToken)];
        ThrowOnErrors(findings);

        var sorted = CapturePlanMapper.Sort(input);
        var previewStories = sorted.Select(s => new PlanPreviewStory(s.Story.Title!, s.Wave.Text, s.Story.Lane, s.Story.Tasks?.Count ?? 0, Total(s.Story.Tasks ?? []))).ToList();
        findings = [.. findings, .. BelowMedians(input, resolved.Key, await actuals.MediansAsync(resolved.Id, cancellationToken))];
        var preview = new CapturePlanPreview(
            resolved.Key, openUrl, false, target?.Key ?? feature.Title ?? "", previewStories,
            previewStories.Count + previewStories.Sum(s => s.Tasks) + (target is null ? 1 : 0),
            Total([.. sorted.SelectMany(s => s.Story.Tasks ?? [])]),
            [.. findings.Where(f => f.Severity == PlanFindingSeverity.Warning).Select(f => new PlanWarning(f.Field, f.Message))],
            envelope.Seal(PlanKind, resolved.Id, new CapturePlanSeal(CapturePlanDigest.Of(input), target?.Id, Guid.NewGuid())), (int)PlanEnvelope.Lifetime.TotalMinutes);
        return PlanningReply.Of(preview, $"Preview of the plan for {resolved.Key}; nothing is created yet. Call capture_plan again with the same arguments and the `plan` value from the JSON below to create it.");
    }

    // An existing Feature needs a measure too: its own or the plan's. The shape rules ask a new one for it.
    private static IEnumerable<PlanFinding> MeasureMissing(CapturePlanFeature feature, CapturePlanTarget? existing)
        => existing is { HasMeasure: false } && feature.Measure is null ? [PlanShapeRules.MeasureMissing] : [];

    // What the tasks' sizes add up to, as an estimate that is a sum. The rules have passed, so every task has a size.
    private static McpEstimate Total(IReadOnlyList<CapturePlanTask> tasks)
        => McpEstimate.From(new TokenEstimateDto(null, tasks.Sum(task => task.SizeTokens() ?? 0), 0, 0, false))!;

    // The tasks of a plan, each with its argument path.
    private static IEnumerable<(string Path, CapturePlanTask Task)> Tasks(CapturePlanInput input)
        => input.Stories!.SelectMany((story, s) => (story.Tasks ?? []).Select((task, t) => ($"stories[{s}].tasks[{t}]", task)));

    private static IEnumerable<PlanFinding> PointsLeftOut(CapturePlanInput input)
        => Tasks(input)
            .Where(at => at.Task.Points is not null)
            .Select(at => new PlanFinding(PlanFindingSeverity.Warning, $"{at.Path}.points", "This project estimates in tokens, so points are left out."));

    // A task sized under what finished tasks of its model role really used. The medians leave out a role with too few.
    private static IEnumerable<PlanFinding> BelowMedians(CapturePlanInput input, string projectKey, IReadOnlyDictionary<string, RoleMedian> medians)
    {
        foreach (var (path, task) in Tasks(input))
        {
            if (task.Model is { } model && medians.TryGetValue(model.Trim(), out var median)
                && task.SizeTokens() is { } size && size < median.MedianK * 1000L)
            {
                yield return new PlanFinding(PlanFindingSeverity.Warning, $"{path}.context_k",
                    $"Finished {model.Trim()} tasks in {projectKey} used a median of {TokenFormat.Format(median.MedianK * 1000L)}; this task is budgeted at {PlanShapeRules.Written(size, median.MedianK * 1000L)}.");
            }
        }
    }

    private static void ThrowOnErrors(IReadOnlyList<PlanFinding> findings)
    {
        if (findings.Where(f => f.Severity == PlanFindingSeverity.Error).ToList() is { Count: > 0 } errors)
        {
            throw ApiException.Validation(string.Join(" ", errors.Select(e => $"{e.Field}: {e.Message}")), errors[0].Field);
        }
    }
}
