namespace ShipLean.Contracts.Design;

public sealed record DesignTierDto(string Id, string Name, string What, int Passed, IReadOnlyList<DesignCheckDto> Checks);
