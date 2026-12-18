using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

public sealed record DesignCheckResult(string Id, DesignCheckState State, string Found);
