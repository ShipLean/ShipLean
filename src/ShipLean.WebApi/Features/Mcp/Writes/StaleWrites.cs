using System.Data.Common;
using Agoda.IoC.Core;
using ShipLean.Application.WorkItems.History;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Writes;

// The stale-write rule every MCP tool that patches one item shares (#13 principle 6). With the revision the caller supplied, a
// stale write is a conflict. Without one the tool read the revision itself, so on a stale write it retries once with the
// fresh revision, only when the other change touched none of the fields this call writes; otherwise it reports the conflict,
// naming who changed what. It is also where a refused move of a locked state gets the way out added to its message.
[RegisterPerRequest]
public sealed class StaleWrites(IWorkItemStore store, IStateLockReads stateLocks, ICurrentRequest request)
{
    private const string OtherSessionWayOut = " Nothing was written. Leave the state out, or try again when the agent is done.";

    // Only a session token says which agent is calling. Any other caller may be the agent that holds the state.
    private const string UnknownCallerWayOut = OtherSessionWayOut + " If you are that agent, end your final message with a shiplean-state block that names the next state instead.";
    private const string RunningAgentWayOut = " You are the agent working on it: end your final message with a shiplean-state block that names the next state.";

    public async Task<WriteResult> PatchAsync(Guid id, string key, WorkItemChanges changes, int revision, bool callerSuppliedRevision, CancellationToken cancellationToken)
        => await PatchAsync(id, key, changes, revision, callerSuppliedRevision, null, cancellationToken);

    // via: the MCP tool name a Feature status stamp records ("set_status").
    public async Task<WriteResult> PatchAsync(Guid id, string key, WorkItemChanges changes, int revision, bool callerSuppliedRevision, string? via, CancellationToken cancellationToken)
        => await PatchAsync(id, key, changes, revision, callerSuppliedRevision, via, null, cancellationToken);

    // inTransaction: runs inside the patch's transaction (WriteOptions.InTransaction), so what it writes commits with the patch or
    // not at all. On the one retry it runs again, in the retry's transaction.
    public async Task<WriteResult> PatchAsync(
        Guid id, string key, WorkItemChanges changes, int revision, bool callerSuppliedRevision, string? via, Func<DbTransaction, CancellationToken, Task>? inTransaction, CancellationToken cancellationToken)
    {
        try
        {
            return await WriteAsync(id, key, changes, revision, callerSuppliedRevision, via, inTransaction, cancellationToken);
        }
        catch (ApiException refused) when (refused.Code == ApiErrorCodes.StateLocked)
        {
            throw ApiException.StateLocked(refused.Message + await WayOutAsync(id, cancellationToken));
        }
    }

    // The agent whose run holds the item is told to name the next state, and another session's agent to leave the state out.
    private async Task<string> WayOutAsync(Guid id, CancellationToken cancellationToken)
    {
        if (request.Items?.TryGetValue(AgentClaims.SessionItemKey, out var item) != true || item is not AgentSessionTokenIdentity caller)
        {
            return UnknownCallerWayOut;
        }

        var locks = await stateLocks.ForItemsAsync([id], cancellationToken);
        return locks.TryGetValue(id, out var held) && held.SessionId == caller.SessionId ? RunningAgentWayOut : OtherSessionWayOut;
    }

    private async Task<WriteResult> WriteAsync(
        Guid id, string key, WorkItemChanges changes, int revision, bool callerSuppliedRevision, string? via, Func<DbTransaction, CancellationToken, Task>? inTransaction, CancellationToken cancellationToken)
    {
        var options = WriteOptions.User with { Via = via, InTransaction = inTransaction };
        var outcome = await store.PatchAsync(id, new WorkItemPatch(revision, changes), options, cancellationToken);
        if (outcome.Written is { } written)
        {
            return written;
        }

        var conflict = outcome.Conflict!;
        var mine = Fields(changes);
        if (callerSuppliedRevision || conflict.TheirChanges.SelectMany(r => r.Changes).Any(c => mine.Contains(c.Field)))
        {
            throw ApiException.Conflict(Describe(key, conflict));
        }

        var retry = await store.PatchAsync(id, new WorkItemPatch(conflict.Current.Revision, changes), options, cancellationToken);
        return retry.Written ?? throw ApiException.Conflict(Describe(key, retry.Conflict!));
    }

    // The field ids a patch writes, as a revision records them.
    public static IReadOnlyList<string> Fields(WorkItemChanges changes)
    {
        var fields = new List<string>();
        void Add(bool set, string field)
        {
            if (set)
            {
                fields.Add(field);
            }
        }

        Add(changes.Title is not null, FieldIds.Title);
        Add(changes.State is not null, FieldIds.State);
        Add(changes.Assignee is not null, FieldIds.Assignee);
        Add(changes.Priority is not null, FieldIds.Priority);
        Add(changes.Points is not null, FieldIds.Points);
        Add(changes.EstimateTokens is not null, FieldIds.EstimateTokens);
        Add(changes.Tags is not null, FieldIds.Tags);
        Add(changes.Sprint is not null, FieldIds.Sprint);
        Add(changes.Parent is not null, FieldIds.Parent);
        Add(changes.Severity is not null, FieldIds.Severity);
        Add(changes.FoundBeforeRelease is not null, FieldIds.FoundBeforeRelease);
        Add(changes.Description is not null, FieldIds.Description);
        Add(changes.Goal is not null, FieldIds.Goal);
        Add(changes.StatusLine is not null, FieldIds.StatusLine);
        Add(changes.SharedBranch is not null, FieldIds.SharedBranch);
        Add(changes.Measure is not null, FieldIds.Measure);
        Add(changes.AcceptanceCriteria is not null, FieldIds.AcceptanceCriteria);
        Add(changes.ReproSteps is not null, FieldIds.ReproSteps);
        Add(changes.AddLinks.Count + changes.RemoveLinkIds.Count > 0, FieldIds.Links);
        return fields;
    }

    private static string Describe(string key, ConflictDto conflict)
    {
        var theirs = conflict.TheirChanges.Select(r =>
        {
            var who = r.ChangedBy?.Name ?? "Someone";
            var via = r.AgentName is { } agent ? $" via {agent}" : string.Empty;
            var what = string.Join(", ", r.Changes.Select(EstimateHistoryLabels.Labelled).Select(c => c.ToLabel is { } to ? $"{c.Field} to {to}" : c.Field));
            return $"{who}{via} changed {what}";
        });
        return $"{key} changed while this was being written (it is now at revision {conflict.Current.Revision}), so nothing was saved. {string.Join("; ", theirs)}. Look at {key} again and decide.";
    }
}
