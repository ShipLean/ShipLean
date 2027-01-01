using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Markdown;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;

namespace ShipLean.WebApi.Features.Mcp.Tools.Capture;

[McpServerToolType]
internal sealed class CaptureTools(
    ProjectResolver projects, ItemResolver itemResolver, IProjectAccess access, IWorkItemStore store, PlanEnvelope envelope, CaptureSupport support, PlanRecheck recheck, ITokenEstimates estimates, ISprintsGate sprintsGate)
{
    private const string PlanKind = "capture_work";

    [McpServerTool(Name = "capture_work"), McpScope(McpScopes.Write, PreviewScope = McpScopes.Read, PreviewWhenManyOf = "items"), McpPayload]
    [Description("Put new work in the backlog: up to 100 epics, features, stories, bugs or tasks from the conversation, each with its title, description, acceptance criteria, repro steps, severity, points, tags, priority, parent and sprint; a project that estimates in tokens takes estimate instead of points. One item is created straight away. Several items come back as a preview and a plan; call again with that plan to create exactly those items in one go. Name the project when the user is in more than one. When the items are already in a file or are over about 20 KB, upload a JSON object holding them, like {\"items\": [...]}, with create_payload_upload (curl -T) and pass payload instead of items.")]
    public async Task<CallToolResult> CaptureWork(
        [Description("The items to create, 1 to 100. Left out when you pass a plan.")] IReadOnlyList<CaptureItem>? items = null,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The plan a preview returned. Creates exactly what it holds and ignores items.")] string? plan = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);

        if (plan is not null)
        {
            var sealedPlan = envelope.Open<CapturePlan>(PlanKind, plan, resolved.Id);
            if (await recheck.StaleReasonAsync(resolved.Id, sealedPlan.Items, cancellationToken) is { } stale)
            {
                throw ApiException.Conflict($"{stale} since the preview, so nothing was created. Call capture_work again with the items to preview again.");
            }
            return await CreateAsync(resolved, sealedPlan.Items, cancellationToken);
        }

        if (items is null || items.Count == 0)
        {
            throw ApiException.Validation("Pass at least one item to capture.", "items");
        }
        if (items.Count > CaptureSupport.MaxItems)
        {
            throw ApiException.Validation($"Capture at most {CaptureSupport.MaxItems} items at a time; you passed {items.Count}.", "items");
        }

        // Refused before the sprints are looked up, so that "current" with none running and a preview both say why.
        if (items.Any(CaptureSupport.NamesSprint))
        {
            await sprintsGate.RequireEnabledAsync(resolved.Id, cancellationToken);
        }

        var planned = new List<PlannedItem>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            planned.Add(await support.PlanAsync(items[i], resolved, i, cancellationToken));
        }

        if (planned.Count == 1)
        {
            return await CreateAsync(resolved, planned, cancellationToken);
        }

        var url = await support.BaseUrlAsync(cancellationToken);
        var tokens = await estimates.UnitAsync(resolved.Id, cancellationToken) == EstimateUnit.Tokens;
        var notices = OtherUnitNotices(planned, tokens);
        var preview = new CapturePreview(
            resolved.Key, McpOpenUrls.Backlog(url, resolved.Key, "stories"), false,
            [.. planned.Select(p => new PreviewItem(CaptureSupport.TypeName(p.Type), p.Title, p.ParentKey, p.SprintName,
                tokens ? null : p.Points, tokens ? McpEstimate.From(new TokenEstimateDto(p.EstimateTokens, null, p.EstimateTokens ?? 0, 0, false)) : null))],
            envelope.Seal(PlanKind, resolved.Id, new CapturePlan(planned)), (int)PlanEnvelope.Lifetime.TotalMinutes, notices);
        var next = notices.Count == 0
            ? "Call capture_work again with the `plan` value from the JSON below to create them."
            : $"{string.Join(" ", notices)} Call capture_work again with the items corrected to preview again.";
        return CaptureSupport.Reply(preview, $"Preview of {planned.Count} items for {resolved.Key}; nothing is created yet. {next}");
    }

    // The store refuses these on apply; a preview shows only the project's unit, so it has to say which items carry the other one.
    private static IReadOnlyList<string> OtherUnitNotices(IReadOnlyList<PlannedItem> planned, bool tokens)
    {
        var at = planned.Select((p, i) => (Item: p, Index: i))
            .Where(x => tokens ? x.Item.Points is not null : x.Item.EstimateTokens is not null)
            .Select(x => $"items[{x.Index}]")
            .ToList();
        if (at.Count == 0)
        {
            return [];
        }

        var (unit, wrong, instead) = tokens
            ? ("tokens", "points", "Send an estimate, such as 60k, instead of points.")
            : ("story points", "an estimate", "Send points instead of estimate.");
        return [$"This project estimates in {unit}, so these items can't be created with {wrong}: {string.Join(", ", at)}. {instead}"];
    }

    [McpServerTool(Name = "break_down"), McpScope(McpScopes.Write), McpPayload]
    [Description("Split a story, bug or action item into child tasks, or a feature into stories (or an epic into features), from a list of titles with optional points, description (Markdown) and tags. Up to 100 children, created together. They take the parent's sprint, or none in a project with sprints off; the parent's state is left alone. When the children are already in a file or are over about 20 KB, upload a JSON object holding them, like {\"children\": [...]}, with create_payload_upload (curl -T) and pass payload instead of children.")]
    public async Task<CallToolResult> BreakDown(
        [Description("The parent's key, such as SHIP-12.")] string parent,
        [Description("The children, 1 to 100.")] IReadOnlyList<BreakDownChild>? children = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await itemResolver.ResolveAsync(parent, ProjectRole.Member, field: "parent", cancellationToken: cancellationToken);
        if (children is null)
        {
            throw ApiException.Validation("Pass children, or upload them with create_payload_upload and pass payload.", "children");
        }
        if (children.Count == 0 || children.Count > CaptureSupport.MaxItems)
        {
            throw ApiException.Validation($"Pass 1 to {CaptureSupport.MaxItems} children.", "children");
        }
        if (children.Any(c => string.IsNullOrWhiteSpace(c.Title)))
        {
            throw ApiException.Validation("Every child needs a title.", "children");
        }
        if (children.Any(c => c.Description?.Length > MarkdownRenderer.MaxLength))
        {
            throw ApiException.Validation($"A child's description is too long; the limit is {MarkdownRenderer.MaxLength:N0} characters.", "children");
        }

        if (children.Any(c => c.Tags?.Any(string.IsNullOrWhiteSpace) == true))
        {
            throw ApiException.Validation("A child's tags can't be null or blank.", "children");
        }

        var snapshot = await store.GetAsync(resolved.Id, cancellationToken);
        var childType = snapshot.Type switch
        {
            WorkItemTypeId.Epic => WorkItemTypeId.Feature,
            WorkItemTypeId.Feature => WorkItemTypeId.Story,
            WorkItemTypeId.Story or WorkItemTypeId.Bug or WorkItemTypeId.Action => WorkItemTypeId.Task,
            _ => throw ApiException.Validation($"{resolved.Key} is a {CaptureSupport.TypeName(snapshot.Type)}; only an epic, feature, story, bug or action item can be broken down.", "parent"),
        };

        // A parent's old sprint is not handed down once sprints are off: the store would refuse the children.
        var sprintId = await sprintsGate.IsEnabledAsync(snapshot.ProjectId, cancellationToken) ? snapshot.SprintId : null;
        var planned = children
            .Select((c, i) => new PlannedItem(childType, c.Title!.Trim(), c.Description, [], null, null, c.Points, [.. c.Tags ?? []], null, resolved.Id, resolved.Key, sprintId, null,
                EstimateTokens: EstimateArgument.Tokens(c.Estimate, $"children[{i}].estimate")))
            .ToList();
        return await CreateAsync(await support.ProjectOfAsync(resolved, cancellationToken), planned, cancellationToken);
    }

    private async Task<CallToolResult> CreateAsync(ResolvedProject project, IReadOnlyList<PlannedItem> planned, CancellationToken cancellationToken)
    {
        IReadOnlyList<WriteOutcome> outcomes;
        if (planned.Count == 1)
        {
            outcomes = [await store.CreateAsync(CaptureSupport.ToCreate(project.Id, planned[0]), WriteOptions.User, cancellationToken)];
        }
        else
        {
            outcomes = await store.CreateManyAsync([.. planned.Select(p => CaptureSupport.ToCreate(project.Id, p))], WriteOptions.User, cancellationToken);
        }

        var result = await support.CreatedAsync(project, planned, outcomes, cancellationToken);
        return CaptureSupport.Reply(result, $"Created {string.Join(", ", result.Items.Select(i => i.Key))} in {project.Key}.");
    }
}
