namespace ShipLean.Contracts.Usage;

// POST api/projects/{id}/usage/board-tags-displayed: the SPA reports the Display tags checkbox of a board changed. Level is the board:
// features, stories or epics. Shown is what the checkbox became.
public sealed record BoardTagsDisplayedDto(string Level, bool Shown);
