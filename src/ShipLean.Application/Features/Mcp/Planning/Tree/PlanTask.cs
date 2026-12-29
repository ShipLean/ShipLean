using ShipLean.Application.Plans;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Mcp.Planning.Tree;

// One sub-agent's slice. Description is its brief; Tags are its parsed plan tags (model, ctx); Orphan is the orphan tag,
// set on the tasks a report's "left undone" items became. EstimateTokens is the task's own estimate; when it has one,
// Tags.ContextK is that estimate in thousands, whatever its ctx: tag says.
public sealed record PlanTask(
    Guid Id, string Key, string Title, string Description, string StateName, StateCategory Category, string? Assignee,
    PlanTaskTags Tags, bool Orphan, long? EstimateTokens = null);
