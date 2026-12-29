namespace ShipLean.Contracts.Delays;

// BuildHours is building + waiting for merge + between tasks; time left open is not in it. WaitingHours is waiting for merge + between tasks.
public sealed record FeatureDelays(Guid FeatureId, double BuildHours, double WaitingHours, IReadOnlyList<FeatureDelay> Delays);
