namespace ShipLean.Contracts.Usage;

// POST api/projects/{id}/usage/board-opened-from-item: the SPA reports a click on a link to a board. From is where
// the link was: epicFields (an Epic's fields strip, to the Features board), featureFields (a Feature's fields strip, to its task board),
// featureStories (the Task board link on a Feature's Stories and bugs heading) or taskBoards (a Feature's row on the Task boards page).
// Never an item's key.
public sealed record BoardOpenedFromItemDto(string From);
