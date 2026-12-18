namespace ShipLean.Application.Features.Design;

internal sealed record CssBlock(IReadOnlyList<CssDeclaration> Declarations, IReadOnlyList<CssRule> Rules);
