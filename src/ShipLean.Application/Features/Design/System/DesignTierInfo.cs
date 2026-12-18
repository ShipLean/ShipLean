namespace ShipLean.Application.Features.Design;

public sealed record DesignTierInfo(string Id, string Name, string What, IReadOnlyList<DesignCheckInfo> Checks);
