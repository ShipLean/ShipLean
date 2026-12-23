namespace ShipLean.Contracts.Usage;

// POST api/projects/{id}/usage/board-tag-filtered: the SPA reports a tag filter started on a board (the first tag or No tags turned on
// while none was). Level is the board: features, stories or epics. From is where it started: menu (the Tags menu) or card (a click on
// a card's tag). Never a tag's name: people type them.
public sealed record BoardTagFilteredDto(string Level, string From);
