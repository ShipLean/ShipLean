namespace ShipLean.Application.Features.Design;

// Scales: type, space, radius, shadow. Logo: mark, mark-dark, lockup-light, lockup-dark, mono, favicon. Screens: surface to folders.
// OtherPaths: components.* and app.*.theme, only checked to exist.
public sealed record DesignManifest(
    string Name, int Tier, string Tokens, IReadOnlyDictionary<string, string> Roles,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Scales,
    IReadOnlyDictionary<string, string> Logo,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Screens,
    IReadOnlyList<string> OtherPaths);
