using ShipLean.Contracts.Refs;
using System.Data.Common;
using Agoda.IoC.Core;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Webhooks;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Webhooks;

// What a pull or merge request event does, the same for every provider:
//   1. links it to each Story, Task or Bug whose key its title, source branch or "ShipLean IDs:" body line names, and to
//      the Stories and Bugs of a Feature that body line names, unless that item has (or had, before someone archived it)
//      a link to it;
//   2. records its state for the link cards, when any item links to it;
//   3. on a merge or a close, moves each linked item that isn't Completed or Removed to its type's first Completed state,
//      once every pull or merge request the item links to is merged or closed and at least one of them merged.
// Writes go through IWorkItemStore as webhook writes, so history names the pull or merge request and the board's live
// updates show them. A stale revision (someone saved the item meanwhile) is read again and retried. An item whose state an
// automation's agent holds is not closed yet: the close is kept on its run and applied when the agent is done.
[RegisterPerRequest]
public sealed class PullRequestSync(NpgsqlDataSource dataSource, IWorkItemStore store, IHeldCloses heldCloses, IProjectEvents events, TimeProvider time,
    ILogger<PullRequestSync> logger)
{
    private const int Attempts = 3;

    public async Task<WebhookResultDto> ApplyAsync(PullRequestEvent pullRequest, CancellationToken cancellationToken)
    {
        var linked = await AutoLinkAsync(pullRequest, cancellationToken);
        await RecordStateAsync(pullRequest, cancellationToken);
        var closed = pullRequest.State is LinkCardState.Merged or LinkCardState.Closed ? await CloseAsync(pullRequest, cancellationToken) : [];
        return new WebhookResultDto(WebhookOutcome.Processed, linked, closed);
    }

    private async Task<IReadOnlyList<string>> AutoLinkAsync(PullRequestEvent pullRequest, CancellationToken cancellationToken)
    {
        var bodyKeys = TicketKeys.InBody(pullRequest.Body);
        var keys = TicketKeys.In(pullRequest.Title, pullRequest.SourceBranch, bodyKeys);
        if (keys.Count == 0)
        {
            return [];
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var tickets = await connection.QueryAsync<TicketRow>(new CommandDefinition(
            """
            SELECT w.id, w.key, w.revision FROM work_item w
            LEFT JOIN work_item feature ON feature.id = w.parent_id AND feature.type = 'feature'
            WHERE ((w.key = ANY(@keys) AND (w.type = ANY(@storyLevel) OR w.type = 'task'))
                   OR (feature.key = ANY(@bodyKeys) AND w.type = ANY(@storyLevel)))
              AND NOT EXISTS (SELECT 1 FROM work_item_link l
                              WHERE l.source_id = w.id AND l.link_type = 'url' AND link_url_key(l.url) = link_url_key(@url))
            ORDER BY w.key
            LIMIT @limit
            """,
            new
            {
                keys = keys.Select(k => k.Key).ToArray(),
                bodyKeys = bodyKeys.ToArray(),
                url = pullRequest.Url,
                storyLevel = WorkItemTypeRules.StoryLevelDb,
                limit = TicketKeys.MaxItems,
            },
            cancellationToken: cancellationToken));

        var linked = new List<string>();
        foreach (var ticket in tickets)
        {
            // An item not named itself came from its Feature's key in the body line.
            var matchedOn = keys.Where(k => k.Key == ticket.Key).Select(k => k.MatchedOn).DefaultIfEmpty(AutoLinkMatch.Body).First();
            var changes = new WorkItemChanges { AddLinks = [new LinkValue(LinkType.Url, null, null, pullRequest.Url, pullRequest.Title)] };
            var options = WriteOptions.FromWebhook(pullRequest.Reference, (transaction, ct) => MarkAutoLinkAsync(transaction, ticket.Id, pullRequest, matchedOn, ct));
            if (await PatchAsync(ticket.Id, ticket.Revision, changes, options, cancellationToken))
            {
                linked.Add(ticket.Key);
            }
        }
        return linked;
    }

    // Inside the store's transaction: the link it just added is the webhook's, found by that.
    private static Task MarkAutoLinkAsync(DbTransaction transaction, Guid itemId, PullRequestEvent pullRequest, AutoLinkMatch matchedOn, CancellationToken cancellationToken)
        => transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            UPDATE work_item_link SET added_via = @via, matched_on = @matchedOn
            WHERE source_id = @itemId AND link_type = 'url' AND archived_at IS NULL AND created_by IS NULL AND added_via IS NULL
              AND link_url_key(url) = link_url_key(@url)
            """,
            new { itemId, via = Db(pullRequest.Provider), matchedOn = Db(matchedOn), url = pullRequest.Url }, transaction, cancellationToken: cancellationToken));

    // Only for a pull or merge request some item links to, so subscribing a busy org stores nothing for unlinked ones.
    // A merged GitHub pull request also stores its merge commit and merge time (D14, "fixed in").
    // An event older than the stored one changes nothing and publishes nothing; a change publishes linksChanged once for each
    // work item with a live link to it, so open Feature pages refetch their cards.
    private async Task RecordStateAsync(PullRequestEvent pullRequest, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var items = await connection.QueryAsync<ChangedItem>(new CommandDefinition(
            """
            WITH changed AS (
            INSERT INTO link_state (url_key, url, state, title, as_of, source, merge_commit_sha, merged_at, created_at, updated_at)
            SELECT link_url_key(@url), @url, @state, @title, @asOf, @source, @mergeCommitSha, @mergedAt, @now, @now
            WHERE EXISTS (SELECT 1 FROM work_item_link l
                          WHERE l.link_type = 'url' AND l.archived_at IS NULL AND link_url_key(l.url) = link_url_key(@url))
            ON CONFLICT (url_key) DO UPDATE
                SET url = EXCLUDED.url, state = EXCLUDED.state, title = EXCLUDED.title, as_of = EXCLUDED.as_of,
                    source = EXCLUDED.source, merge_commit_sha = EXCLUDED.merge_commit_sha, merged_at = EXCLUDED.merged_at,
                    updated_at = EXCLUDED.updated_at
                WHERE link_state.as_of <= EXCLUDED.as_of
            RETURNING url_key)
            SELECT DISTINCT l.source_id AS workItemId, w.project_id AS projectId
            FROM changed c
            JOIN work_item_link l ON l.link_type = 'url' AND l.archived_at IS NULL AND link_url_key(l.url) = c.url_key
            JOIN work_item w ON w.id = l.source_id
            """,
            new
            {
                url = pullRequest.Url,
                state = Db(pullRequest.State),
                title = pullRequest.Title,
                asOf = pullRequest.AsOf,
                source = Db(pullRequest.Provider),
                mergeCommitSha = pullRequest.MergeCommitSha,
                mergedAt = pullRequest.MergedAt,
                now = time.GetUtcNow(),
            },
            cancellationToken: cancellationToken));
        foreach (var item in items)
        {
            await events.PublishAsync(new LinksChanged(item.ProjectId, item.WorkItemId));
        }
    }

    private async Task<IReadOnlyList<string>> CloseAsync(PullRequestEvent pullRequest, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            ids = [.. await connection.QueryAsync<Guid>(new CommandDefinition(
                """
                SELECT DISTINCT l.source_id FROM work_item_link l
                WHERE l.link_type = 'url' AND l.archived_at IS NULL AND link_url_key(l.url) = link_url_key(@url)
                """,
                new { url = pullRequest.Url }, cancellationToken: cancellationToken))];
        }

        var closed = new List<string>();
        foreach (var id in ids)
        {
            if (await CloseItemAsync(id, pullRequest.Reference, cancellationToken) is { } key)
            {
                closed.Add(key);
            }
        }
        return closed;
    }

    // The item's key when this call closed it. Null when it is not to be closed, or the close is kept for later.
    private async Task<string?> CloseItemAsync(Guid id, string webhook, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var candidate = await CloseCandidateAsync(id, cancellationToken);
            if (candidate is null || await heldCloses.HoldAsync(id, webhook, cancellationToken))
            {
                return null;
            }

            if (await TryCloseAsync(id, candidate, webhook, cancellationToken))
            {
                return candidate.Key;
            }
        }

        // An agent may have taken the state on the last try: the close is kept then, or the merge would be lost.
        if (!await heldCloses.HoldAsync(id, webhook, cancellationToken))
        {
            logger.LogWarning("Work item {WorkItemId} was not closed by its merged pull request: it changed on each of {Attempts} tries", id, Attempts);
        }

        return null;
    }

    // False when the item has to be looked at again: someone saved it meanwhile, or an agent has just taken its state.
    private async Task<bool> TryCloseAsync(Guid id, CloseRow candidate, string webhook, CancellationToken cancellationToken)
    {
        var changes = new WorkItemChanges { State = new FieldSet<Guid>(candidate.DoneStateId) };
        try
        {
            var outcome = await store.PatchAsync(id, new WorkItemPatch(candidate.Revision, changes), WriteOptions.FromWebhook(webhook), cancellationToken);
            return outcome.Written is not null;
        }
        catch (ApiException refused) when (refused.Code == ApiErrorCodes.StateLocked)
        {
            return false;
        }
    }

    // The item's key, revision and its type's first Completed state when the close rule says to close it now; null when
    // it is already Completed or Removed, a linked pull or merge request is still open or unknown, none merged, or the
    // type has no Completed state. The revision is read first, so a change after it makes the close stale.
    private async Task<CloseRow?> CloseCandidateAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var item = await connection.QuerySingleAsync<ItemRow>(new CommandDefinition(
            "SELECT key, revision FROM work_item WHERE id = @id", new { id }, transaction, cancellationToken: cancellationToken));
        return await heldCloses.StillDueAsync(id, transaction, cancellationToken) is { } done ? new CloseRow(item.Key, item.Revision, done) : null;
    }

    private Task<bool> PatchAsync(Guid id, int revision, WorkItemChanges changes, WriteOptions options, CancellationToken cancellationToken)
        => LinkWrites.PatchAsync(store, id, revision, changes, options, cancellationToken);

    private static string Db<T>(T value) where T : struct, Enum => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private sealed record ChangedItem(Guid WorkItemId, Guid ProjectId);

    private sealed record TicketRow(Guid Id, string Key, int Revision);

    private sealed record ItemRow(string Key, int Revision);

    private sealed record CloseRow(string Key, int Revision, Guid DoneStateId);
}
