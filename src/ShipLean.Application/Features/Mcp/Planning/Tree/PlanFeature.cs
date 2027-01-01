using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Mcp.Planning.Tree;

// The plan's Feature. Goal is its Goal field ("" when unset); Description holds the ## Contracts section; SharedBranch is the
// branch its agents push to, null when it has none; Measure is null until one is set.
public sealed record PlanFeature(Guid Id, string ProjectKey, string Key, string Title, string Goal, string Description, string? SharedBranch, FeatureMeasure? Measure = null);
