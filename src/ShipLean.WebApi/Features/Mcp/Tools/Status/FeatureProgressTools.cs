using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Status;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Tools.Status;

[McpServerToolType]
internal sealed class FeatureProgressTools(
    ItemResolver items,
    FeatureProgressReads reads,
    IWorkTreeReads tree,
    ITokenEstimates estimates,
    IAgentAddresses addresses,
    ISprintsGate gate)
{
    private const int MaxOpenChildren = 100;

    [McpServerTool(Name = "feature_progress"), McpScope(McpScopes.Read)]
    [Description("How a feature or epic is going: how many stories, bugs, tasks and nested features under it are open and closed, the points done against the total, and the open ones (tasks included, listed with their story as parent) with their state and, in a project with sprints on, the sprint they are in, plus the Feature board link for a feature. The same numbers the Features board shows. A token project reports the item's estimate and, per type, the token total and what is left instead of points. Use it for 'how is the Payments epic going?'.")]
    public async Task<CallToolResult> FeatureProgress(
        [Description("The key of the epic or feature, such as SHIP-12.")] string item,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var sprintsOn = await gate.IsEnabledAsync(resolved.ProjectId, cancellationToken);
        var head = await reads.HeadAsync(resolved.Id, cancellationToken);
        var rollups = await tree.RollupsAsync(resolved.ProjectId, [resolved.Id], null, cancellationToken);
        var descendants = await tree.DescendantsAsync(resolved.ProjectId, resolved.Id, null, cancellationToken);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;

        var shown = await estimates.ForAsync(resolved.ProjectId, [resolved.Id, .. descendants.Select(d => d.Id)], cancellationToken);
        var parents = descendants.ToDictionary(d => d.Id, d => d.ParentId);
        // A removed Feature is not among the descendants, but the Features under it still sit under the one above.
        var featureParents = shown is null ? [] : await reads.FeatureParentsAsync(resolved.ProjectId, cancellationToken);
        Guid? ParentOf(Guid id) => featureParents.TryGetValue(id, out var feature) ? feature : parents.GetValueOrDefault(id);
        var byType = rollups.Select(r =>
        {
            if (shown is null)
            {
                return new FeatureProgressResult.TypeProgress(Word(r.Type), r.Open, r.Closed, Done(r), r.TotalPoints, r.Unestimated);
            }
            var group = descendants.Where(d => d.Type.Id == r.Type).Select(d => (d.Id, shown[d.Id])).ToList();
            var tokens = McpTokenTotal.From(TokenTotals.Total(group, ParentOf))!;
            return new FeatureProgressResult.TypeProgress(Word(r.Type), r.Open, r.Closed, null, null, tokens.Unestimated, tokens);
        }).ToList();
        var pointed = shown is null ? rollups.Where(r => WorkItemTypeRules.IsStoryLevel(r.Type) && r.TotalPoints is not null).ToList() : [];
        var open = descendants.Where(d => d.State.Category != StateCategory.Completed).ToList();
        var keys = descendants.ToDictionary(d => d.Id, d => d.Key);
        keys[resolved.Id] = resolved.Key;
        var openChildren = open
            .Take(MaxOpenChildren)
            .Select(d => new FeatureProgressResult.OpenChild(d.Key, d.Title, Word(d.Type.Id), d.ParentId is { } p && keys.TryGetValue(p, out var parentKey) ? parentKey : null, d.State.Name, sprintsOn ? d.Sprint?.Name : null, d.Assignee?.Name, shown is null ? d.Points : null, McpEstimate.From(shown?[d.Id])))
            .ToList();

        var result = new FeatureProgressResult(
            head.ProjectKey, McpOpenUrls.WorkItem(issuer, head.ProjectKey, resolved.Key),
            resolved.Key, head.Title, head.Type, head.State, byType,
            pointed.Count > 0 ? pointed.Sum(r => Done(r) ?? 0) : null, pointed.Count > 0 ? pointed.Sum(r => r.TotalPoints ?? 0) : null,
            open.Count, openChildren,
            string.Equals(head.Type, nameof(WorkItemTypeId.Feature), StringComparison.OrdinalIgnoreCase) ? McpOpenUrls.FeatureBoard(issuer, head.ProjectKey, resolved.Key) : null,
            McpEstimate.From(shown?[resolved.Id]));
        var closed = rollups.Sum(r => r.Closed);
        return StatusReply.Of(result, $"{resolved.Key} {head.Title}: {closed} of {closed + rollups.Sum(r => r.Open)} items under it are done, {open.Count} open.{(shown is null ? string.Empty : $" Estimate {result.Estimate!.Label} tokens.")}");
    }

    private static decimal? Done(WorkTreeRollupDto rollup) => rollup.TotalPoints - (rollup.OpenPoints ?? 0);

    private static string Word(WorkItemTypeId type) => type.ToString().ToLowerInvariant();
}
