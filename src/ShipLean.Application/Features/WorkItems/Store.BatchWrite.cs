using Dapper;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItems;

public sealed partial class WorkItemStore : IWorkItemBatchWriter
{
    // The partial write behind the bulk endpoint, in one transaction: the project's write lock, then every row lock, once (the order
    // PatchMany takes). A row whose expected revision is out of date is left out and reported, and so is a row that changes a state an
    // automation holds (none of its fields are written); the others are patched in request
    // order, then each block of equal placements is placed in request order. A bad value on any row throws and rolls everything back.
    // A position-only row (no changes) is not revision-checked, as a reorder isn't.
    public Task<BatchWriteOutcome> WriteBatchAsync(IReadOnlyList<BatchWrite> items, WriteOptions options, Guid? projectId = null, CancellationToken cancellationToken = default)
        => WriteAsync(options, async scope =>
        {
            if (items.Select(i => i.Id).Distinct().Count() != items.Count)
            {
                throw ApiException.Validation("A work item can only appear once in a batch.");
            }

            var rows = await LockAsync(scope, [.. items.Select(i => i.Id)], cancellationToken);
            if (projectId is { } only && rows.Values.Any(r => r.ProjectId != only))
            {
                throw ApiException.NotFound("Work item not found.");
            }

            var behind = new List<(Guid Id, int ExpectedRevision)>();
            var fresh = new List<BatchWrite>();
            foreach (var item in items)
            {
                if (item.Changes is not null && rows[item.Id].Revision != item.ExpectedRevision)
                {
                    behind.Add((item.Id, item.ExpectedRevision));
                }
                else
                {
                    fresh.Add(item);
                }
            }

            var stale = await _reads.ConflictsAsync(scope.Connection, scope.Transaction, behind, cancellationToken);
            var held = await HeldStateChangesAsync(scope, fresh, rows, cancellationToken);
            var locked = fresh.Where(i => held.ContainsKey(i.Id)).Select(i => LockedRow(held[i.Id])).ToList();
            var live = fresh.Where(i => !held.ContainsKey(i.Id)).ToList();
            if (live.Count == 0)
            {
                return (new BatchWriteOutcome([], stale, locked), false);
            }

            await RunBeforePatchAsync(scope, options, cancellationToken);
            var written = new List<WriteResult>(live.Count);

            // One read of the links of every patched row that leaves its links alone, not one per row: a row's links are its own, so another
            // row's patch can't change them. A row that adds or removes links reads them as any write does (a removal may name a meeting's link).
            var owned = await WorkItemQueries.OwnedLinksAsync(scope.Connection, scope.Transaction, [.. live.Where(i => i.Changes is not null && !TouchesLinks(i.Changes)).Select(i => i.Id)], cancellationToken);
            foreach (var item in live)
            {
                written.Add(await WriteOneAsync(scope, item, rows[item.Id], owned, cancellationToken));
            }

            await PlaceBlocksAsync(scope, live, rows, cancellationToken);
            return (new BatchWriteOutcome(written, stale, locked), true);
        }, cancellationToken);

    // The rows that would change a held state. The rows are locked, so none of these items can be claimed before the write.
    // A silent session that speaks again can still make its old run held; the lock then refuses the whole batch and nothing is written.
    private Task<IReadOnlyDictionary<Guid, HeldState>> HeldStateChangesAsync(
        WriteScope scope, IReadOnlyList<BatchWrite> items, IReadOnlyDictionary<Guid, WorkItemRow> rows, CancellationToken cancellationToken)
        => stateLockReads.HeldAsync(
            [.. items.Where(i => i.Changes?.State is { } state && state.Value != rows[i.Id].StateId).Select(i => i.Id)], scope.Transaction, cancellationToken);

    private static LockedRowDto LockedRow(HeldState held) => new(held.WorkItemId, held.Key, held.Message, held.AgentName);

    // Consecutive rows with an equal placement form a block, which lands in request order whichever slot it is for.
    private async Task<WriteResult> WriteOneAsync(WriteScope scope, BatchWrite item, WorkItemRow row, IReadOnlyDictionary<Guid, IReadOnlyList<LinkSnapshot>> owned, CancellationToken cancellationToken)
    {
        if (item.Changes is null)
        {
            return new WriteResult(item.Id, row.Key, row.Revision, [], []);
        }

        return TouchesLinks(item.Changes)
            ? await PatchOneAsync(scope, row, item.Changes, cancellationToken)
            : await PatchOneAsync(scope, row, item.Changes, owned.GetValueOrDefault(item.Id) ?? [], cancellationToken);
    }

    // Before Clean runs, so a list sent as an explicit null counts as empty here too.
    private static bool TouchesLinks(WorkItemChanges changes) => changes.AddLinks is { Count: > 0 } || changes.RemoveLinkIds is { Count: > 0 };

    private static async Task PlaceBlocksAsync(WriteScope scope, IReadOnlyList<BatchWrite> live, IReadOnlyDictionary<Guid, WorkItemRow> rows, CancellationToken cancellationToken)
    {
        // Runs over the live sequence: a row with no placement ends a block, a stale or locked row (already left out) does not.
        for (var start = 0; start < live.Count;)
        {
            if (live[start].Placement is null)
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < live.Count && live[end].Placement == live[start].Placement)
            {
                end++;
            }

            var block = live.Skip(start).Take(end - start).Select(i => i.Id).ToList();
            var placement = live[start].Placement!;
            if (placement.Slot == BatchSlot.Before && placement.BeforeItemId is { } target && block.Contains(target))
            {
                throw ApiException.Validation("A row can't be placed before a row of the same write.");
            }

            var projectId = rows[block[0]].ProjectId;
            var orderScope = OrderScope.Backlog(projectId);
            var anchor = placement.Slot switch
            {
                BatchSlot.First => await TopOutsideAsync(scope, projectId, block, cancellationToken),
                BatchSlot.Before => placement.BeforeItemId,
                _ => null,
            };
            foreach (var id in block)
            {
                // Every member goes in front of the same anchor, so the block stays in request order; no anchor means the bottom.
                var order = await WorkItemOrdering.KeyAsync(scope, orderScope, id, anchor is null ? Slot.Last : Slot.BeforeOrLast, anchor, cancellationToken);
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE work_item SET backlog_order = @order WHERE id = @id", new { id, order }, scope.Transaction, cancellationToken: cancellationToken));
                scope.Publish([new WorkItemReordered(projectId, id, order)]);
            }

            start = end;
        }
    }

    // The top row of the backlog that isn't part of the block, or null when the block is the whole backlog.
    private static Task<Guid?> TopOutsideAsync(WriteScope scope, Guid projectId, List<Guid> block, CancellationToken cancellationToken)
        => scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT id FROM work_item WHERE project_id = @projectId AND id <> ALL(@block) ORDER BY backlog_order, id LIMIT 1",
            new { projectId, block = block.ToArray() }, scope.Transaction, cancellationToken: cancellationToken));
}
