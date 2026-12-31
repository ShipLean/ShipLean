using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Agent;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview;

// POST api/work-items/{id}/design/batches and .../design/session/end. Access first, then the gate, then the work (C6): the batch is inserted `sending` with its items'
// batch_id in one transaction, handed to the design's session, then set `working` with the session's id; if the hand-over throws it is `failed` and its items unsent.
[RegisterPerRequest]
public sealed class DesignBatchCommands(
    IProjectAccess access,
    IDesignReviewGate gate,
    NpgsqlDataSource dataSource,
    IDesignSessions sessions,
    ITransferTokens transfers,
    IAgentAddresses addresses,
    IPromptResolver prompts,
    IDesignReviewEvents events,
    ICurrentUser currentUser,
    TimeProvider clock,
    IViewerZone viewerZone)
{
    public const string AgentStamp = DesignAgentName.Value;

    private static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(24);

    private const string DesignSql =
        """
        SELECT a.id, a.design, a.content_type AS contentType, w.key AS itemKey, w.project_id AS projectId,
               (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = a.work_item_id AND v.name = a.name AND (v.created_at, v.id) <= (a.created_at, a.id)) AS version
        FROM attachment a JOIN work_item w ON w.id = a.work_item_id
        WHERE a.work_item_id = @featureId AND a.name = @name AND a.archived_at IS NULL AND w.type = 'feature'
        """;

    private const string InsertBatchSql =
        """
        INSERT INTO design_batch (id, work_item_id, design_name, attachment_id, message, sent_by, created_at, state)
        VALUES (@id, @featureId, @name, @attachmentId, @message, @sentBy, @now, 'sending')
        """;

    private const string StampSql =
        """
        WITH a AS (UPDATE design_answer SET batch_id = @id WHERE id = ANY(@answers) RETURNING id)
        UPDATE design_comment SET batch_id = @id WHERE id = ANY(@comments)
        """;

    private const string WorkingSql = "UPDATE design_batch SET state = 'working', agent_session_id = @sessionId WHERE id = @id AND state = 'sending'";

    private const string FailSql =
        """
        WITH failed AS (UPDATE design_batch SET state = 'failed', detail = @detail, finished_at = @now WHERE id = @id RETURNING id),
        a AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id = @id RETURNING id)
        UPDATE design_comment SET batch_id = NULL WHERE batch_id = @id
        """;

    private const string LockSql = "SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))";

    public async Task<DesignBatchDto> SendAsync(Guid workItemId, DesignBatchRequest request, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        Validate(request);
        var now = clock.GetUtcNow();
        var name = request.DesignName;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var design = await connection.QuerySingleOrDefaultAsync<DesignRow>(new CommandDefinition(DesignSql, new { featureId = workItemId, name }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such design on this Feature.");
        if (!design.Design)
        {
            throw ApiException.NotADesign("That file is not marked as a design to review.");
        }

        var batchId = Guid.NewGuid();
        string promptText;
        string startText;
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            await connection.ExecuteAsync(new CommandDefinition(LockSql, new { key = $"design-batch:{workItemId}:{name}" }, transaction, cancellationToken: cancellationToken));
            await DesignBatchSettling.SettleAsync(connection, transaction, sessions, workItemId, name, now, cancellationToken);
            if (await DesignBatchSettling.HasOpenAsync(connection, transaction, workItemId, name, cancellationToken))
            {
                throw ApiException.DesignAgentBusy("A batch is already with the agent. Your items wait for the next one.");
            }

            var fresh = await sessions.LiveAsync(workItemId, name, cancellationToken) is null;
            var items = await DesignBatchItemReader.ReadAsync(connection, transaction, workItemId, name, request.Items.ToHashSet(), fresh, cancellationToken);
            if (items.Count == 0 && string.IsNullOrWhiteSpace(request.Message))
            {
                throw ApiException.Validation("Tick something to send, or write a message.");
            }

            await connection.ExecuteAsync(new CommandDefinition(
                InsertBatchSql, new { id = batchId, featureId = workItemId, name, attachmentId = design.Id, message = request.Message, sentBy = currentUser.Id, now }, transaction, cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition(
                StampSql, new { id = batchId, answers = items.StampedAnswers.ToArray(), comments = items.StampedComments.ToArray() }, transaction, cancellationToken: cancellationToken));

            await transfers.RevokeAsync(TransferKind.DesignUpload, workItemId, name, transaction, cancellationToken);
            var download = await transfers.IssueAsync(
                new NewTransfer(TransferKind.Download, workItemId, design.Id, name, design.ContentType, currentUser.Id, null, AgentStamp, LinkLifetime), transaction, cancellationToken);
            var upload = await transfers.IssueAsync(
                new NewTransfer(TransferKind.DesignUpload, workItemId, null, name, design.ContentType, currentUser.Id, null, AgentStamp, LinkLifetime, Design: true), transaction, cancellationToken);
            var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer.TrimEnd('/');
            promptText = DesignBatchPrompt.PromptText(new DesignBatchPromptInput(
                name, design.Version, request.Message, items,
                $"{issuer}/api/downloads/{Uri.EscapeDataString(download.Token)}", $"{issuer}/api/uploads/design?token={Uri.EscapeDataString(upload.Token)}"));
            // A design session has no MCP tools, so it gets the text of the guide's files.
            var guide = await prompts.ResolveAsync(
                new PromptRequest(projectId, PromptKey.Design, PromptAgents.Other, design.ItemKey, currentUser.Id, InlineFiles: true), cancellationToken);
            startText = DesignBatchPrompt.StartText(guide.WithFiles(guide.Text), promptText);
            await transaction.CommitAsync(cancellationToken);
        }

        await events.ChangedAsync(projectId, workItemId, name, DesignReviewChange.Batch, cancellationToken: cancellationToken);
        DesignSessionSent sent;
        try
        {
            sent = await sessions.SendAsync(workItemId, name, currentUser.Id, startText, promptText, cancellationToken);
        }
        catch (Exception exception)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                FailSql, new { id = batchId, now, detail = exception is ApiException ? exception.Message : "The agent session could not be reached." }, cancellationToken: CancellationToken.None));
            await events.ChangedAsync(projectId, workItemId, name, DesignReviewChange.Batch, cancellationToken: CancellationToken.None);
            throw;
        }

        // The batch must still be `sending`: if End or a settle failed it while the session was starting, it stays failed and the session just started is ended again.
        var working = await connection.ExecuteAsync(new CommandDefinition(WorkingSql, new { id = batchId, sessionId = sent.SessionId }, cancellationToken: CancellationToken.None));
        // Ends it only when this send started it and no other open batch is on it: a session that was already live belongs to whoever is using it.
        if (working == 0 && sent.Started && !await DesignBatchSettling.HasOpenOnSessionAsync(connection, workItemId, name, sent.SessionId, CancellationToken.None))
        {
            await sessions.EndAsync(workItemId, name, currentUser.Id, CancellationToken.None);
        }

        await events.ChangedAsync(projectId, workItemId, name, DesignReviewChange.Batch, cancellationToken: cancellationToken);
        return await ReadBatchAsync(connection, batchId, now, cancellationToken);
    }

    public async Task EndAsync(Guid workItemId, DesignSessionEndRequest request, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.DesignName))
        {
            throw ApiException.Validation("Say which design's session to end.");
        }

        await sessions.EndAsync(workItemId, request.DesignName, currentUser.Id, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await DesignBatchSettling.FailOpenAsync(connection, workItemId, request.DesignName, clock.GetUtcNow(), cancellationToken);
        await events.ChangedAsync(projectId, workItemId, request.DesignName, DesignReviewChange.Batch, cancellationToken: cancellationToken);
    }

    private async Task<Guid> RequireAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return projectId;
    }

    private static void Validate(DesignBatchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DesignName))
        {
            throw ApiException.Validation("Say which design to send: designName is required.");
        }

        if (request.Items is null)
        {
            throw ApiException.Validation("Say what to send: items is required.");
        }

        if (request.Items.Count > DesignReviewLimits.BatchItems)
        {
            throw ApiException.Validation($"A batch holds at most {DesignReviewLimits.BatchItems} items.");
        }

        if (request.Message is { Length: > DesignReviewLimits.BatchMessage })
        {
            throw ApiException.Validation($"A batch message is at most {DesignReviewLimits.BatchMessage} characters.");
        }
    }

    private async Task<DesignBatchDto> ReadBatchAsync(NpgsqlConnection connection, Guid batchId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await DesignBatchRows.ReadAsync(connection, batchId, null, null, now, viewerZone.Zone, cancellationToken);
        return rows.Single();
    }

    private sealed record DesignRow(Guid Id, bool Design, string ContentType, string ItemKey, Guid ProjectId, int Version);
}
