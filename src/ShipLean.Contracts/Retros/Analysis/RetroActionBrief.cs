namespace ShipLean.Contracts.Retros.Analysis;

// What an agent says about one action item, before ShipLean turns it into the item's text.
public sealed record RetroActionBrief(
    string Problem, IReadOnlyList<RetroActionExample> Examples, IReadOnlyList<RetroActionOption> Options,
    IReadOnlyList<string> Questions, IReadOnlyList<string> AcceptanceCriteria);
