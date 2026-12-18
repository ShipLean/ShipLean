using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// What the engine read from one commit; persisted as the row's reading. Tier is what the repository earned (0 to 4); ClaimedTier is what
// its manifest says. Checks holds every catalogue id, in order.
public sealed record DesignReading(
    string Name, string? Look, int Tier, int ClaimedTier, IReadOnlyList<DesignRoleDto> Roles, DesignScalesDto Scales,
    string? FontBody, string? FontMono, IReadOnlyList<DesignLogoDto> Logos, IReadOnlyList<DesignCheckResult> Checks,
    string TokensPath, string TokensCss, string? ReadmePath, string? Readme, IReadOnlyList<string> ScreenFolders);
