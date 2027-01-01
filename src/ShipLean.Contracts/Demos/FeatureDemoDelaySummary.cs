namespace ShipLean.Contracts.Demos;

// The big delays of the Features covered. Explained means a cause and a proposed change.
public sealed record FeatureDemoDelaySummary(int Total, int Explained, double WaitingHours, double BuildHours);
