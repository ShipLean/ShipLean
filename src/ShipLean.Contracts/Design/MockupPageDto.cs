namespace ShipLean.Contracts.Design;

// A marked HTML page on a Feature: a screen mock-up, a design, or both. Design is true for a design to review; OpenComments is its open design comments.
public sealed record MockupPageDto(Guid Id, string Name, long SizeBytes, bool Design = false, int OpenComments = 0);
