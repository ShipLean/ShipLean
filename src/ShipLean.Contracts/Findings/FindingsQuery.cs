namespace ShipLean.Contracts.Findings;

// The Findings page's filter: one installation, or null for all.
public sealed record FindingsQuery(string? Installation = null);
