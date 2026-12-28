namespace ShipLean.WebApi.Features.Mcp.Planning;

// Every file path of the repository a plan works in, as PlanRepoFiles listed it. Ref is the branch it was listed on. Complete is
// false when the code host did not list everything, so a path that isn't here may still exist.
public sealed record PlanRepoTree(IReadOnlySet<string> Paths, bool Complete, string Ref);
