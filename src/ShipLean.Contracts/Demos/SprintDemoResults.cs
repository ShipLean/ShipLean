namespace ShipLean.Contracts.Demos;

// The Features finished two sprints before the demo's sprint. Sprint names that sprint; their numbers run from the day after it ended to
// the last day of the demo's sprint.
public sealed record SprintDemoResults(string Sprint, DateOnly NumbersFrom, DateOnly NumbersTo, IReadOnlyList<SprintDemoResultsFeature> Features);
