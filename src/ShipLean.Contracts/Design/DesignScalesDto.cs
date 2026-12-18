namespace ShipLean.Contracts.Design;

public sealed record DesignScalesDto(
    IReadOnlyList<DesignScaleTokenDto> Type, IReadOnlyList<DesignScaleTokenDto> Space, IReadOnlyList<DesignScaleTokenDto> Radius, IReadOnlyList<DesignScaleTokenDto> Shadow);
