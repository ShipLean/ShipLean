namespace ShipLean.Contracts.Design;

public sealed record DesignSystemDetailDto(
    string Name, string? Look, int Tier, string TierLabel, string Headline, IReadOnlyList<DesignTierDto> Tiers,
    IReadOnlyList<DesignRoleDto> Roles, DesignScalesDto Scales, string? FontBody, string? FontMono,
    IReadOnlyList<DesignLogoDto> Logos, string TokensCss, IReadOnlyList<DesignAgentFileDto> AgentFiles, string TryPrompt);
