using System.ComponentModel;
using System.Globalization;
using System.Text;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Backlog;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Refs;
using ShipLean.Core;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Status;

namespace ShipLean.WebApi.Features.Mcp.Tools.Backlog;

// The two read-only looks that prepare a planning session or a review: is the backlog in shape, and how did the sprint go.
[McpServerToolType]
internal sealed class BacklogReviewTools(
    ProjectResolver projects,
    SprintResolver sprints,
    IWorkTreeReads tree,
    ISprintMetrics metrics,
    BacklogReads reads,
    IAgentAddresses addresses,
    ITokenEstimates estimates,
    TimeProvider clock)
{
    private const int MaxTop = 100;
    private const string OversizedNote = "Over 100k; consider splitting it.";

    [McpServerTool(Name = "review_backlog"), McpScope(McpScopes.Read)]
    [Description("Is the backlog in shape? Looks at the top of the stack of one level (stories, features or epics) and flags what is unestimated (stories and bugs), has no acceptance criteria (stories), has no parent (below epics), has not changed in a while, or looks like another item's duplicate (titles that share most of their words). Use it before planning a sprint. In a token project unestimated means no estimate of its own and none under it, and each open Task under the items looked at whose own estimate is over 100,000 tokens is listed too, flagged over_100k.")]
    public async Task<CallToolResult> ReviewBacklog(
        [Description("The project key, such as SHIP. Leave out for the person's most recent project.")] string? project = null,
        [Description("stories (stories and bugs), features or epics. Defaults to stories.")] string level = "stories",
        [Description("How many items from the top of the stack to look at, 1 to 100. Defaults to 25.")] int top = 25,
        [Description("An item is stale when it has not changed for this many days. Defaults to 30.")] int stale_days = 30,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        if (top is < 1 or > MaxTop)
        {
            throw ApiException.Validation($"top must be between 1 and {MaxTop}.", "top");
        }
        if (stale_days < 1)
        {
            throw ApiException.Validation("stale_days must be at least 1.", "stale_days");
        }

        var stackLevel = (level ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "stories" or "story" => StackLevel.Requirement,
            "features" or "feature" => StackLevel.Feature,
            "epics" or "epic" => StackLevel.Epic,
            _ => throw ApiException.Validation($"\"{level}\" is not a level. Use stories, features or epics.", "level"),
        };
        var stack = await tree.StackAsync(resolved.Id, stackLevel, null, includeCompleted: false, cancellationToken);
        var shown = await estimates.ForAsync(resolved.Id, [.. stack.Take(top).Select(row => row.Id)], cancellationToken);
        var findings = BacklogReviewer.Review(stack, clock.GetUtcNow(), stale_days, top, shown);
        var oversized = shown is null ? [] : await OversizedTasksAsync(resolved.Id, findings, cancellationToken);

        var counts = new FlagCounts(Count(findings, "unestimated"), Count(findings, "no_acceptance_criteria"), Count(findings, "no_parent"), Count(findings, "stale"), Count(findings, "likely_duplicate"));
        var levelName = stackLevel switch { StackLevel.Feature => "features", StackLevel.Epic => "epics", _ => "stories" };
        var result = new ReviewBacklogResult(
            resolved.Key, McpOpenUrls.Backlog((await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer, resolved.Key, levelName),
            levelName, stale_days, findings.Count, counts,
            [
                .. findings.Select(f => Item(f, McpEstimate.From(shown?[f.Id]))),
                .. oversized.Select(o => Item(o.Finding, o.Estimate, OversizedNote)),
            ]);
        return StatusReply.Of(result, $"Top {findings.Count} {levelName} of {resolved.Key}: {counts.Unestimated} unestimated, {counts.NoAcceptanceCriteria} without acceptance criteria, {counts.NoParent} without a parent, {counts.Stale} stale, {counts.LikelyDuplicate} likely duplicates.{(oversized.Count > 0 ? $" {oversized.Count} tasks under them are over 100k." : string.Empty)}");
    }

    [McpServerTool(Name = "sprint_review"), McpScope(McpScopes.Read)]
    [Description("What the sprint review and the retro need: points completed against committed (the sprint metrics' numbers), the stories carried over unfinished, the ones added after the sprint began, the velocity of the last few ended sprints, and how the features the sprint worked on are doing. Comes as data and as plain text sections to paste into a doc.")]
    public async Task<CallToolResult> SprintReview(
        [Description("The project key, such as SHIP. Leave out for the most recent project.")] string? project = null,
        [Description("current, next, or a sprint name. Defaults to current; name the sprint that just ended to review it.")] string sprint = "current",
        [Description("How many ended sprints the velocity trend shows, 1 to 12. Defaults to 3.")] int velocity_sprints = 3,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        if (velocity_sprints is < 1 or > 12)
        {
            throw ApiException.Validation("velocity_sprints must be between 1 and 12.", "velocity_sprints");
        }

        var resolvedSprint = await sprints.ResolveAsync(resolved.Id, sprint, cancellationToken: cancellationToken);
        var sprintMetrics = await metrics.GetSprintAsync(resolvedSprint.Id, cancellationToken);
        var total = McpTokenTotal.From(sprintMetrics.Tokens);
        var outcomes = await metrics.GetSprintItemsAsync(resolvedSprint.Id, cancellationToken);
        var velocity = total is not null ? [] : (await metrics.GetVelocityAsync(resolved.Id, cancellationToken)).Sprints.TakeLast(velocity_sprints)
            .Select(v => new VelocityPoint(v.SprintName, v.Committed, v.Completed)).ToList();
        var features = await FeatureLinesAsync(resolved.Id, resolvedSprint.Id, cancellationToken);
        var shown = total is null ? null : await estimates.ForAsync(resolved.Id, [.. outcomes.Select(o => o.Id)], cancellationToken);
        ReviewStory Story(SprintItemOutcomeDto o) => new(o.Key, o.Title, total is null ? o.Points : null, McpEstimate.From(shown?[o.Id]));

        var carried = outcomes.Where(o => o.CarriedOver).Select(Story).ToList();
        var added = outcomes.Where(o => o.AddedMidSprint).Select(Story).ToList();
        var sections = new List<ReviewSection>
        {
            total is null
                ? new("Completed against committed", $"{Points(sprintMetrics.Completed)} of {Points(sprintMetrics.Committed)} committed points completed; {Points(sprintMetrics.Remaining)} remaining.")
                : new("Tokens", $"{total.Describe("in the sprint")}."),
            new("Carried over", List(carried, "Nothing is carried over.")),
            new("Added mid-sprint", List(added, "Nothing was added after the sprint began.")),
        };
        if (total is null)
        {
            sections.Add(new("Velocity", velocity.Count == 0 ? "No sprint has ended yet." : string.Join('\n', velocity.Select(v => $"{v.Sprint}: {Points(v.Completed)} completed of {Points(v.Committed)} committed"))));
        }
        sections.Add(new("Feature progress", features.Count == 0 ? "No feature has stories in this sprint." : string.Join('\n', features.Select(FeatureText))));

        var result = new SprintReviewResult(
            resolved.Key, McpOpenUrls.SprintBacklog((await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer, resolved.Key, resolvedSprint.Id),
            resolvedSprint.Name,
            total is null ? sprintMetrics.Committed : null, total is null ? sprintMetrics.Completed : null, total is null ? sprintMetrics.Remaining : null,
            carried, added, velocity, features, sections, total, total is null ? null : TokenWords.NoCapacity);
        var headline = total is null
            ? $"{Points(sprintMetrics.Completed)} of {Points(sprintMetrics.Committed)} points completed"
            : total.Describe("tokens in the sprint");
        return StatusReply.Of(result, $"{resolvedSprint.Name} ({resolved.Key}): {headline}, {carried.Count} carried over, {added.Count} added mid-sprint.");
    }

    // The open Tasks under the rows looked at whose own estimate is over the limit.
    private async Task<List<(BacklogFinding Finding, McpEstimate? Estimate)>> OversizedTasksAsync(
        Guid projectId, IReadOnlyList<BacklogFinding> rows, CancellationToken cancellationToken)
    {
        var tasks = new Dictionary<Guid, WorkTreeItemDto>();
        foreach (var row in rows)
        {
            foreach (var task in await tree.DescendantsAsync(projectId, row.Id, WorkItemTypeId.Task, cancellationToken))
            {
                if (task.State.Category != StateCategory.Completed)
                {
                    tasks.TryAdd(task.Id, task);
                }
            }
        }

        var shown = await estimates.ForAsync(projectId, tasks.Keys, cancellationToken);
        return [.. tasks.Values
            .Where(task => shown?[task.Id].Own > BacklogReviewer.OversizedTokens)
            .Select(task => (BacklogReviewer.Oversized(task), McpEstimate.From(shown![task.Id])))];
    }

    private async Task<List<FeatureLine>> FeatureLinesAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
    {
        var features = await reads.FeaturesAsync(sprintId, cancellationToken);
        if (features.Count == 0)
        {
            return [];
        }

        var rollups = await tree.RollupsAsync(projectId, [.. features.Select(f => f.Id)], null, cancellationToken);
        var shown = await estimates.ForAsync(projectId, [.. features.Select(f => f.Id)], cancellationToken);
        return [.. features.Select(feature =>
        {
            var own = rollups.Where(r => r.ParentId == feature.Id && WorkItemTypeRules.IsStoryLevel(r.Type)).ToList();
            var total = shown is null && own.Any(r => r.TotalPoints is not null) ? own.Sum(r => r.TotalPoints ?? 0) : (decimal?)null;
            var done = total is null ? null : total - own.Sum(r => r.OpenPoints ?? 0);
            var tokens = shown?[feature.Id];
            return new FeatureLine(
                feature.Key, feature.Title, own.Sum(r => r.Open), own.Sum(r => r.Closed), done, total,
                McpEstimate.From(tokens), tokens is null ? null : McpTokenTotal.From(TokenTotals.Total([tokens])));
        })];
    }

    private static ReviewedItem Item(BacklogFinding f, McpEstimate? estimate, string? note = null)
        => new(f.Key, f.Title, f.Type, f.State, f.Points, f.DaysSinceChange, f.Flags, f.Duplicates, estimate, note);

    private static string FeatureText(FeatureLine f)
    {
        var line = $"{f.Key} {f.Title}: {f.Closed} closed, {f.Open} open";
        if (f.Tokens is { } tokens)
        {
            return $"{line}, {tokens.Describe()}";
        }
        return f.PointsTotal is { } total ? $"{line}, {Points(f.PointsDone ?? 0)} of {Points(total)} points" : line;
    }

    private static int Count(IReadOnlyList<BacklogFinding> findings, string flag) => findings.Count(f => f.Flags.Contains(flag));

    private static string Points(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string List(IReadOnlyList<ReviewStory> stories, string none)
    {
        if (stories.Count == 0)
        {
            return none;
        }

        var text = new StringBuilder();
        foreach (var story in stories)
        {
            text.Append(CultureInfo.InvariantCulture, $"{story.Key} {story.Title}{Size(story)}\n");
        }

        return text.ToString().TrimEnd();
    }

    private static string Size(ReviewStory story)
    {
        if (story.Estimate is { } estimate)
        {
            return $" ({estimate.Label})";
        }
        return story.Points is { } points ? $" ({Points(points)} points)" : string.Empty;
    }
}
