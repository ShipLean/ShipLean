using ShipLean.Contracts.Automations;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Contracts.Backlog;

// A stale item is not an error: it comes back in Stale and every other item is written. An item whose state is held comes back in
// Locked ([] when none) the same way. All three lists are in request order.
public sealed record BulkWriteResult(IReadOnlyList<WriteResult> Written, IReadOnlyList<ConflictDto> Stale, IReadOnlyList<LockedRowDto>? Locked = null)
{
    public IReadOnlyList<LockedRowDto> Locked { get; init; } = Locked ?? [];
}
