namespace ShipLean.Application.Features.Design;

// One role of docs/design-system.md. Surfaces are the roles it is drawn on (and checked against); Needs is the contrast it must reach there.
internal sealed record DesignRoleSpec(string Role, string Description, bool Optional, bool IsBackground, decimal? Needs, params string[] Surfaces);
