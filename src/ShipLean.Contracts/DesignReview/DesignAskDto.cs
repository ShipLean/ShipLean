namespace ShipLean.Contracts.DesignReview;

// One data-lavish-question the current version names that is a decision or question on the Feature. Ref is "D4" or "Q2". SettledLabel is set once the ask is answered.
// Text is the ask's own text, not the page's.
public sealed record DesignAskDto(string Ref, DesignAskKind Kind, int Number, string Text, IReadOnlyList<DesignAskOptionDto> Options, string? SettledLabel);
