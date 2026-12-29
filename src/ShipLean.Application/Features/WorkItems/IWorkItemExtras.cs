using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItems;

// What a single work item read adds after the read model is built, outside any transaction: the item's rollups and what waits
// on the caller and the state lock. WorkItemReads calls ApplyAsync at the end of GetAsync and GetByKeyAsync, and ApplyListAsync at the end
// of ListAsync.
public interface IWorkItemExtras
{
    // For readers that never apply extras (the store's conflict read): returns the item unchanged.
    public static readonly IWorkItemExtras None = new NoWorkItemExtras();

    Task<WorkItemDto> ApplyAsync(WorkItemDto item, CancellationToken cancellationToken);

    // A list gets only the state lock.
    Task<IReadOnlyList<WorkItemDto>> ApplyListAsync(IReadOnlyList<WorkItemDto> items, CancellationToken cancellationToken);
}

internal sealed class NoWorkItemExtras : IWorkItemExtras
{
    public Task<WorkItemDto> ApplyAsync(WorkItemDto item, CancellationToken cancellationToken) => Task.FromResult(item);

    public Task<IReadOnlyList<WorkItemDto>> ApplyListAsync(IReadOnlyList<WorkItemDto> items, CancellationToken cancellationToken) => Task.FromResult(items);
}
