using ShipLean.Contracts.Delays;

namespace ShipLean.Contracts.Retros.Analysis;

// What an analysis says about one delay. A null Cause means unexplained: CauseRef, Evidence and ProposedChange are then null too.
public sealed record RetroAnalysisDelay(
    Guid FeatureId,
    FeatureDelayKind Kind,
    string? CauseRef,
    string? Cause,
    string? Evidence,
    string? ProposedChange,
    Guid? ActionId);
