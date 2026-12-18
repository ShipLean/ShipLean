namespace ShipLean.Application.Features.Design;

// Prelude is the selector list or the at-rule up to its block (or its end, when HasBlock is false).
internal sealed record CssRule(string Prelude, IReadOnlyList<CssDeclaration> Declarations, IReadOnlyList<CssRule> Rules, bool HasBlock);
