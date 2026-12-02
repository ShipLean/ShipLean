using ShipLean.Contracts.TaskChanges;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// One file a plan names, as PlanRepoFiles read it. Ref is the branch it was read on.
public sealed record PlanRepoFile(CommitReadStatus Status, string? Text, string Ref);
