namespace ShipLean.Contracts.Retros.Decide;

// The finished text of one action item. Comment is what goes on an existing item instead of a description.
public sealed record RetroActionBody(string Description, IReadOnlyList<string> AcceptanceCriteria, string Question, IReadOnlyList<string> Options, string Comment);
