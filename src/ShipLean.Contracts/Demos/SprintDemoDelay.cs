using ShipLean.Contracts.Delays;

namespace ShipLean.Contracts.Demos;

// A big delay of a Feature. Evidence is at most three short lines. Cause, ProposedChange and ActionKey are null when unknown.
public sealed record SprintDemoDelay(
    FeatureDelayKind Kind,
    double Hours,
    string Label,
    double ShareOfBuild,
    IReadOnlyList<string> Evidence,
    string? Cause,
    string? ProposedChange,
    string? ActionKey);
