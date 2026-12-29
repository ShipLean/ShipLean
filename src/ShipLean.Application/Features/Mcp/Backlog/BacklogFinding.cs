namespace ShipLean.Application.Features.Mcp.Backlog;

// One backlog row with what is wrong with it. Flags are unestimated, no_acceptance_criteria, no_parent, stale and
// likely_duplicate, and over_100k on a Task of a token project; DaysSinceChange is whole days (null on such a Task); Duplicates are the keys of the rows it looks like.
public sealed record BacklogFinding(
    Guid Id, string Key, string Title, string Type, string State, decimal? Points, int? DaysSinceChange,
    IReadOnlyList<string> Flags, IReadOnlyList<string> Duplicates);
