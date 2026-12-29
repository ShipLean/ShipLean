using ShipLean.Contracts.Automations;

namespace ShipLean.Contracts.WorkItems;

// Written, Stale and Locked are in input order. A stale row, and a row whose state is held (Locked, [] when none), was left out; every
// other row was written.
public sealed record BatchWriteOutcome(IReadOnlyList<WriteResult> Written, IReadOnlyList<ConflictDto> Stale, IReadOnlyList<LockedRowDto>? Locked = null)
{
    public IReadOnlyList<LockedRowDto> Locked { get; init; } = Locked ?? [];
}
