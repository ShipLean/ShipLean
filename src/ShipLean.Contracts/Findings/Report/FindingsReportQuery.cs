namespace ShipLean.Contracts.Findings.Report;

// The periods are the last Days × 24 hours and the same length before.
public sealed record FindingsReportQuery(int Days = 28, IReadOnlyList<string>? Names = null, string? Installation = null, string? ByTag = null);
