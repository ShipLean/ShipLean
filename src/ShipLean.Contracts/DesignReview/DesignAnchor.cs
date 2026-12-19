namespace ShipLean.Contracts.DesignReview;

// Where a design comment sits: a CSS selector for the part, its own name (data-lavish-name, when it has one), the text range inside it
// (null for a whole part), the quoted words and a short HTML snippet. Name, Quote and Snippet come from the page: show them as text only.
public sealed record DesignAnchor(string Selector, string? Name, int? TextStart, int? TextEnd, string Quote, string Snippet);
