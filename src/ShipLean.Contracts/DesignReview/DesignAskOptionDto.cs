namespace ShipLean.Contracts.DesignReview;

// One answer an ask offers. For a decision, Value is "recommended", then "alternative:1", "alternative:2" and so on; for a question with options, each option's text; an open question has none.
// Label is the ask's own option text: it is what is shown before Confirm and what is stored, never the page's label.
public sealed record DesignAskOptionDto(string Value, string Label);
