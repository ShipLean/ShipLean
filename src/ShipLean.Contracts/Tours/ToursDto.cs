namespace ShipLean.Contracts.Tours;

// Seen maps a tour id to the version the user last saw.
public sealed record ToursDto(bool Enabled, IReadOnlyDictionary<string, int> Seen);
