using System.Data.Common;
using System.Text;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.AgentDispatch;

// Maps an item's rows onto the renderer's plain input. A comment's author is a name only (no email leaves for the receiver; the creator's does,
// for the relay's allow-list). A propose session has its own allowlisted loader, LoadProposeAsync. Reads only; the session id and creation time are the caller's.
// Markdown attachments are read through the blob store, in upload order, up to InlineAttachmentBytes in all, counted as they will be sent (UTF-8 bytes
// of the XML-escaped text); the first one that does not fit, and every attachment after it, is left as a link. One that cannot be read (missing or
// failing blob) is a warning in the log, and it and the rest are links too. Without a blob store (a follow-up prompt, which sends no promptContext) all are links.
// Without a scope factory (the same follow-up prompt, which renders neither) no estimate is read.
internal sealed class AgentContextLoader(NpgsqlDataSource dataSource, Lazy<IBlobStore>? blobs = null, ILogger? logger = null, IServiceScopeFactory? scopes = null)
{
    public const int InlineAttachmentBytes = 200 * 1024;

    // A ritual session's input: no item. Reads the project, the person it acts as and the instance's base URL on the connection it is given (the
    // caller's transaction when it has one, so a start opens no connection of its own). The address of the run is built from base_url only.
    public static async Task<AgentContextInput> LoadRitualAsync(DbConnection connection, DbTransaction? transaction, AgentRitualFacts facts, CancellationToken cancellationToken)
    {
        var project = await connection.QuerySingleAsync<AgentProjectInput>(new CommandDefinition(
            "SELECT id::text AS id, key, name FROM project WHERE id = @projectId", new { facts.ProjectId }, transaction, cancellationToken: cancellationToken));
        var creator = await connection.QuerySingleAsync<AgentUserInput>(new CommandDefinition(
            "SELECT id::text AS id, name, email FROM app_user WHERE id = @creatorId", new { facts.CreatorId }, transaction, cancellationToken: cancellationToken));
        var baseUrl = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT base_url FROM instance_settings", transaction: transaction, cancellationToken: cancellationToken));
        var ritual = new AgentRitualInput(
            facts.RitualId.ToString(), facts.Name, project.Key, facts.RunId.ToString(), facts.ScheduledFor,
            McpOpenUrls.RitualRun(string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : baseUrl, project.Key, facts.RitualId, facts.RunId));
        return new AgentContextInput(
            facts.SessionId.ToString(), facts.ConnectionId.ToString(), facts.CreatedAt, creator, project, new AgentRepositoryInput(facts.RepoUrl, facts.BaseBranch),
            null, null, null, [], null, facts.Guidance, Mode: AgentSessionMode.Ritual, Ritual: ritual);
    }

    public async Task<AgentContextInput> LoadAsync(
        Guid workItemId, Guid sessionId, DateTimeOffset createdAt, Guid connectionId, Guid creatorId, AgentRepositoryInput repository, string? guidance, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var item = await connection.QuerySingleOrDefaultAsync<AgentItemRow>(new CommandDefinition(
            """
            SELECT w.id, w.key, w.title, w.description, w.acceptance_criteria::text AS criteria, to_jsonb(w.tags)::text AS tags, p.id AS projectId, p.key AS projectKey, p.name AS projectName,
                   w.type, s.name AS state, au.name AS assignee, CASE WHEN p.sprints_enabled THEN sp.name END AS sprint, w.story_points AS points, w.goal
            FROM work_item w JOIN project p ON p.id = w.project_id JOIN state s ON s.id = w.state_id
            LEFT JOIN app_user au ON au.id = w.assigned_to LEFT JOIN sprint sp ON sp.id = w.sprint_id
            WHERE w.id = @workItemId
            """,
            new { workItemId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("That work item was not found.");
        var creator = await connection.QuerySingleAsync<AgentUserInput>(new CommandDefinition(
            "SELECT id::text AS id, name, email FROM app_user WHERE id = @creatorId", new { creatorId }, cancellationToken: cancellationToken));
        var ancestors = (await connection.QueryAsync<AgentRelatedRow>(new CommandDefinition(
            """
            WITH RECURSIVE up AS (
                SELECT w.id, w.key, w.type, w.title, w.description, w.goal, w.parent_id, 1 AS depth
                FROM work_item w WHERE w.id = (SELECT parent_id FROM work_item WHERE id = @workItemId)
                UNION ALL
                SELECT w.id, w.key, w.type, w.title, w.description, w.goal, w.parent_id, up.depth + 1
                FROM work_item w JOIN up ON w.id = up.parent_id)
            SELECT id, key, type, title, description, goal FROM up ORDER BY depth
            """,
            new { workItemId }, cancellationToken: cancellationToken))).ToList();
        var comments = (await connection.QueryAsync<AgentCommentRow>(new CommandDefinition(
            """
            SELECT c.id, c.author_id AS authorId, coalesce(u.name, '') AS authorName, c.created_at AS createdAt, c.body
            FROM comment c LEFT JOIN app_user u ON u.id = c.author_id
            WHERE c.work_item_id = @workItemId AND c.archived_at IS NULL
            ORDER BY c.created_at, c.id
            """,
            new { workItemId }, cancellationToken: cancellationToken))).ToList();
        var children = (await connection.QueryAsync<AgentChildRow>(new CommandDefinition(
            """
            SELECT c.key, c.title, s.name AS state
            FROM work_item c JOIN state s ON s.id = c.state_id
            WHERE c.parent_id = @workItemId
            ORDER BY c.number, c.id
            """,
            new { workItemId }, cancellationToken: cancellationToken))).ToList();
        var links = (await connection.QueryAsync<AgentLinkRow>(new CommandDefinition(
            """
            SELECT l.link_type AS type, t.key AS targetKey, tp.key AS targetProjectKey, t.title AS targetTitle, l.url, l.title
            FROM work_item_link l LEFT JOIN work_item t ON t.id = l.target_id LEFT JOIN project tp ON tp.id = t.project_id
            WHERE l.source_id = @workItemId AND l.archived_at IS NULL
            ORDER BY l.created_at, l.id
            """,
            new { workItemId }, cancellationToken: cancellationToken))).ToList();
        // An earlier session's run log is left out (D10): it is admin-only, and the session's creator may be a member.
        var attachmentRows = (await connection.QueryAsync<AgentAttachmentRow>(new CommandDefinition(
            """
            SELECT id, name, content_type AS contentType, size_bytes AS sizeBytes, storage_ref AS storageRef
            FROM attachment a WHERE work_item_id = @workItemId AND archived_at IS NULL
              AND NOT EXISTS (SELECT 1 FROM agent_session s WHERE s.run_log_attachment_id = a.id)
            ORDER BY created_at, id
            """,
            new { workItemId }, cancellationToken: cancellationToken))).ToList();
        var baseUrl = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT base_url FROM instance_settings", cancellationToken: cancellationToken));
        // The links come from base_url only (SHIP-1919): the request that started the session chooses its own Host. With none they are relative.
        baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : baseUrl;

        // Released before the estimate and the blobs are read: each may take a connection of its own.
        await connection.CloseAsync();
        var tokens = await TokensAsync(item, cancellationToken);

        string Url(string key) => McpOpenUrls.WorkItem(baseUrl, item.ProjectKey, key);
        AgentRelatedItemInput Related(AgentRelatedRow row) => new(row.Id.ToString(), row.Key, row.Title, Blank(row.Description), Url(row.Key), Goal: Blank(row.Goal));
        var attachments = await AttachmentsAsync(attachmentRows, row => McpOpenUrls.WorkItemAttachment(baseUrl, item.ProjectKey, item.Key, row.Id), cancellationToken);
        var criteria = JsonSerializer.Deserialize<List<ChecklistItem>>(item.Criteria, PersistedJson.Options) ?? [];
        var parent = ancestors.FirstOrDefault();
        var feature = ancestors.FirstOrDefault(a => a.Type == "feature");
        return new AgentContextInput(
            sessionId.ToString(),
            connectionId.ToString(),
            createdAt,
            creator,
            new AgentProjectInput(item.ProjectId.ToString(), item.ProjectKey, item.ProjectName),
            repository,
            new AgentItemInput(
                item.Id.ToString(), item.Key, item.Title, Blank(item.Description), Url(item.Key),
                JsonSerializer.Deserialize<string[]>(item.Tags, PersistedJson.Options) ?? [],
                [.. criteria.Select(c => new AgentCriterionInput(c.Text, c.Done))],
                item.Type, item.State, item.Assignee, item.Sprint, tokens is null ? item.Points : null,
                [.. links.Select(l => l.TargetKey is null
                    ? new AgentLinkInput(l.Type, null, l.Title, l.Url ?? string.Empty)
                    : new AgentLinkInput(l.Type, l.TargetKey, l.TargetTitle, McpOpenUrls.WorkItem(baseUrl, l.TargetProjectKey ?? item.ProjectKey, l.TargetKey)))],
                [.. children.Select(c => new AgentChildInput(c.Key, c.Title, c.State, Url(c.Key)))],
                attachments,
                Blank(item.Goal),
                tokens is null ? null : TokenLabel.Of(tokens[item.Id])),
            parent is null ? null : Related(parent),
            feature is null ? null : Related(feature),
            [.. comments.Select(c => new AgentCommentInput(c.Id.ToString(), new AgentUserInput(c.AuthorId?.ToString() ?? string.Empty, c.AuthorName, string.Empty), c.CreatedAt, c.Body))],
            null,
            guidance,
            null,
            [.. ancestors.Select(a => Related(a) with { Type = a.Type })]);
    }

    // Null in a project that estimates in points. ITokenEstimates is scoped and the loader lives in singletons.
    private async Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> TokensAsync(AgentItemRow item, CancellationToken cancellationToken)
    {
        if (scopes is null)
        {
            return null;
        }
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITokenEstimates>().ForAsync(item.ProjectId, [item.Id], cancellationToken);
    }

    // A propose session's input, built from an allowlist, not by filtering the one above (D10, D17): the github_issue's repository,
    // number, title, body and author login; the comments that have a github_issue_comment provenance row, each by its GitHub login
    // and with the GitHub text stored on that row (never comment.body, which the run-as user can edit); and the related items given.
    // The item contributes only its id and key, the project its id and key (its name is blank), and the creator their id and email
    // (the relay checks the email against its allow-list). The repository is the GitHub issue's own, https://github.com/{owner}/{name},
    // never the project's repo_url, with the given base ref. No description, criteria, ancestors, assignee, attachments, links,
    // instance URLs, project name or people's names. Throws Validation when the item has no github_issue.
    public async Task<AgentContextInput> LoadProposeAsync(
        Guid workItemId, Guid sessionId, DateTimeOffset createdAt, Guid connectionId, Guid creatorId, string baseRef, string? guidance,
        IReadOnlyList<AgentRelatedWork> related, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var issue = await connection.QuerySingleOrDefaultAsync<ProposeIssueRow>(new CommandDefinition(
            """
            SELECT g.id, w.id AS itemId, w.key AS itemKey, p.id AS projectId, p.key AS projectKey,
                   g.repository, g.number, g.author_login AS authorLogin, g.title, g.body
            FROM github_issue g JOIN work_item w ON w.id = g.work_item_id JOIN project p ON p.id = w.project_id
            WHERE g.work_item_id = @workItemId
            ORDER BY g.created_at LIMIT 1
            """,
            new { workItemId }, cancellationToken: cancellationToken))
            ?? throw ApiException.Validation("A propose session needs a work item that a GitHub issue opened.", "mode");
        var creatorEmail = await connection.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT email FROM app_user WHERE id = @creatorId", new { creatorId }, cancellationToken: cancellationToken));
        var comments = (await connection.QueryAsync<ProposeCommentRow>(new CommandDefinition(
            """
            SELECT c.id, m.author_login AS authorLogin, c.created_at AS createdAt, m.body
            FROM github_issue_comment m JOIN comment c ON c.id = m.comment_id
            WHERE m.github_issue_id = @issueId AND c.archived_at IS NULL
            ORDER BY c.created_at, c.id
            """,
            new { issueId = issue.Id }, cancellationToken: cancellationToken))).ToList();

        return new AgentContextInput(
            sessionId.ToString(),
            connectionId.ToString(),
            createdAt,
            new AgentUserInput(creatorId.ToString(), string.Empty, creatorEmail),
            new AgentProjectInput(issue.ProjectId.ToString(), issue.ProjectKey, string.Empty),
            new AgentRepositoryInput($"{Uri.UriSchemeHttps}://{IssueRef.GitHubHost}/{issue.Repository}", baseRef),
            new AgentItemInput(issue.ItemId.ToString(), issue.ItemKey, issue.Title, Blank(issue.Body), string.Empty, [], []),
            null,
            null,
            [.. comments.Select(c => new AgentCommentInput(c.Id.ToString(), new AgentUserInput(string.Empty, c.AuthorLogin, string.Empty), c.CreatedAt, c.Body))],
            null,
            guidance,
            null,
            null,
            AgentSessionMode.Propose,
            new AgentProposeInput(issue.Repository, issue.Number, issue.AuthorLogin, related));
    }

    private async Task<List<AgentAttachmentInput>> AttachmentsAsync(List<AgentAttachmentRow> rows, Func<AgentAttachmentRow, string> url, CancellationToken cancellationToken)
    {
        var result = new List<AgentAttachmentInput>(rows.Count);
        var remaining = InlineAttachmentBytes;
        var full = blobs is null;
        foreach (var row in rows)
        {
            string? text = null;
            if (!full && AttachmentKinds.Of(row.Name, row.ContentType) == AttachmentKind.Markdown)
            {
                var decoded = row.SizeBytes <= remaining ? await TryReadAsync(row, remaining, cancellationToken) : null;
                if (decoded is null)
                {
                    full = true;
                }
                else
                {
                    var sent = Encoding.UTF8.GetByteCount(AgentXml.Escape(decoded));
                    if (sent > remaining)
                    {
                        full = true;
                    }
                    else
                    {
                        remaining -= sent;
                        text = decoded;
                    }
                }
            }
            result.Add(new AgentAttachmentInput(row.Name, row.ContentType, row.SizeBytes, url(row), text));
        }
        return result;
    }

    // The attachment's text, or null when it is missing, longer than limit bytes or unreadable (logged, not thrown, so the session still starts).
    private async Task<string?> TryReadAsync(AgentAttachmentRow row, int limit, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await ReadAsync(row.StorageRef, limit, cancellationToken);
            return bytes is null ? null : Encoding.UTF8.GetString(bytes);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger?.LogWarning(exception, "Attachment {AttachmentId} could not be read for the agent context; it is sent as a link", row.Id);
            return null;
        }
    }

    // The blob's bytes, or null when it is missing or longer than limit.
    private async Task<byte[]?> ReadAsync(string storageRef, int limit, CancellationToken cancellationToken)
    {
        var blob = await blobs!.Value.GetAsync(storageRef, cancellationToken);
        if (blob is null)
        {
            return null;
        }
        await using var stream = blob.Content;
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                return null;
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        return buffer.ToArray();
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
