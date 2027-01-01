namespace ShipLean.Contracts.Findings;

// The request headers the intake reads (K3). None is stored as it came.
public sealed record FindingsSender(string? Origin, string? UserAgent, string? AcceptLanguage);
