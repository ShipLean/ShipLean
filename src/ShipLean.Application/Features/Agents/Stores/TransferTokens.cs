using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Agents.Stores;

// transfer_token: 32 random bytes, base64url, stored as SHA-256 only. A token dies when it expires, is spent (an upload, demo, agentLog, video or videoThumbnail token is spent
// once its upload is claimed (a designUpload token too), and given back if the upload fails; a download is never spent), when the agent authorization that asked for it is revoked, or when
// its user is disabled or their security stamp no longer matches the authorization's.
public sealed class TransferTokens(NpgsqlDataSource dataSource, TimeProvider clock) : ITransferTokens, IProjectTransferTokens
{
    private const string ClaimableKinds = "'upload', 'demo', 'agentLog', 'video', 'videoThumbnail', 'designUpload', 'demoAssetUpload'";

    private static readonly JsonSerializerOptions DraftJson = DraftOptions();

    private sealed record ProjectRow(Guid ProjectId, Guid? AttachmentId, string? AssetDraft, string Name, string ContentType, Guid UserId, string AgentStamp, DateTimeOffset ExpiresAt);

    private sealed record Row(Guid WorkItemId, Guid? AttachmentId, string Name, string ContentType, Guid UserId, string AgentStamp, DateTimeOffset ExpiresAt, Guid? SessionId, Guid? VideoId, bool? ScreenMockup, bool? Design);

    public async Task<IssuedTransfer> IssueAsync(NewTransfer transfer, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await InsertAsync(connection, null, transfer, cancellationToken);
    }

    public Task<IssuedTransfer> IssueAsync(NewTransfer transfer, DbTransaction transaction, CancellationToken cancellationToken = default)
        => InsertAsync(transaction.Connection!, transaction, transfer, cancellationToken);

    public async Task RevokeAsync(TransferKind kind, Guid workItemId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await SetRevokedAsync(connection, null, kind, workItemId, cancellationToken);
    }

    public Task RevokeAsync(TransferKind kind, Guid workItemId, DbTransaction transaction, CancellationToken cancellationToken = default)
        => SetRevokedAsync(transaction.Connection!, transaction, kind, workItemId, cancellationToken);

    public async Task RevokeAsync(TransferKind kind, Guid workItemId, string name, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await SetNameRevokedAsync(connection, null, kind, workItemId, name, cancellationToken);
    }

    public Task RevokeAsync(TransferKind kind, Guid workItemId, string name, DbTransaction transaction, CancellationToken cancellationToken = default)
        => SetNameRevokedAsync(transaction.Connection!, transaction, kind, workItemId, name, cancellationToken);

    public async Task<bool> IsRevokedAsync(string token, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        var rows = (await transaction.Connection!.QueryAsync<DateTimeOffset?>(new CommandDefinition(
            "SELECT revoked_at FROM transfer_token WHERE token_hash = @hash FOR SHARE",
            new { hash = StoreSecrets.Hash(token) }, transaction, cancellationToken: cancellationToken))).ToList();
        return rows.Count == 0 || rows[0] is not null;
    }

    private async Task<IssuedTransfer> InsertAsync(DbConnection connection, DbTransaction? transaction, NewTransfer transfer, CancellationToken cancellationToken)
    {
        var token = StoreSecrets.New();
        var expiresAt = clock.GetUtcNow().Add(transfer.Lifetime ?? ITransferTokens.Lifetime);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO transfer_token (token_hash, kind, work_item_id, attachment_id, name, content_type, user_id, authorization_id, agent_stamp, expires_at, session_id, video_id, screen_mockup, design)
            VALUES (@hash, @kind, @workItemId, @attachmentId, @name, @contentType, @userId, @authorizationId, @agentStamp, @expiresAt, @sessionId, @videoId, @screenMockup, @design)
            """,
            new
            {
                hash = StoreSecrets.Hash(token), kind = Wire(transfer.Kind), transfer.WorkItemId, transfer.AttachmentId, transfer.Name, transfer.ContentType,
                transfer.UserId, transfer.AuthorizationId, transfer.AgentStamp, expiresAt, transfer.SessionId, transfer.VideoId, transfer.ScreenMockup, transfer.Design,
            },
            transaction,
            cancellationToken: cancellationToken));
        return new IssuedTransfer(token, expiresAt);
    }

    private async Task SetRevokedAsync(DbConnection connection, DbTransaction? transaction, TransferKind kind, Guid workItemId, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE transfer_token SET revoked_at = @now WHERE kind = @kind AND work_item_id = @workItemId AND revoked_at IS NULL",
            new { kind = Wire(kind), workItemId, now = clock.GetUtcNow() }, transaction, cancellationToken: cancellationToken));

    private async Task SetNameRevokedAsync(DbConnection connection, DbTransaction? transaction, TransferKind kind, Guid workItemId, string name, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE transfer_token SET revoked_at = @now WHERE kind = @kind AND work_item_id = @workItemId AND name = @name AND used_at IS NULL AND revoked_at IS NULL",
            new { kind = Wire(kind), workItemId, name, now = clock.GetUtcNow() }, transaction, cancellationToken: cancellationToken));

    public async Task<TransferGrant?> FindAsync(TransferKind kind, string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            """
            SELECT t.work_item_id AS workItemId, t.attachment_id AS attachmentId, t.name, t.content_type AS contentType,
                   t.user_id AS userId, t.agent_stamp AS agentStamp, t.expires_at AS expiresAt, t.session_id AS sessionId, t.video_id AS videoId, t.screen_mockup AS screenMockup, t.design AS design
            FROM transfer_token t
            JOIN app_user u ON u.id = t.user_id AND u.disabled_at IS NULL
            LEFT JOIN oauth_authorization a ON a.id = t.authorization_id
            WHERE t.token_hash = @hash AND t.kind = @kind AND t.used_at IS NULL AND t.revoked_at IS NULL AND t.expires_at > @now
              AND (t.authorization_id IS NULL OR (a.revoked_at IS NULL AND a.security_stamp = u.security_stamp))
            """,
            new { hash = StoreSecrets.Hash(token), kind = Wire(kind), now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        return row is null ? null : new TransferGrant(kind, row.WorkItemId, row.AttachmentId, row.Name, row.ContentType, row.UserId, row.AgentStamp, row.ExpiresAt, row.SessionId, row.VideoId, row.ScreenMockup, row.Design);
    }

    public async Task<bool> ClaimAsync(string token, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var claimed = await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE transfer_token SET used_at = @now WHERE token_hash = @hash AND kind IN ({ClaimableKinds}) AND used_at IS NULL AND revoked_at IS NULL AND expires_at > @now",
            new { hash = StoreSecrets.Hash(token), now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        return claimed == 1;
    }

    public async Task ReleaseAsync(string token, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE transfer_token SET used_at = NULL WHERE token_hash = @hash AND kind IN ({ClaimableKinds})",
            new { hash = StoreSecrets.Hash(token) }, cancellationToken: cancellationToken));
    }

    public async Task<IssuedTransfer> IssueAsync(NewProjectTransfer transfer, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        var token = StoreSecrets.New();
        var expiresAt = clock.GetUtcNow().Add(transfer.Lifetime ?? ITransferTokens.Lifetime);
        var parameters = new
        {
            hash = StoreSecrets.Hash(token), kind = Wire(transfer.Kind), transfer.ProjectId, transfer.AttachmentId, transfer.Name, transfer.ContentType,
            transfer.UserId, transfer.AuthorizationId, transfer.AgentStamp, expiresAt,
            draft = transfer.Draft is null ? null : JsonSerializer.Serialize(transfer.Draft, DraftJson),
        };
        const string sql =
            """
            INSERT INTO transfer_token (token_hash, kind, project_id, attachment_id, name, content_type, user_id, authorization_id, agent_stamp, expires_at, asset_draft)
            VALUES (@hash, @kind, @projectId, @attachmentId, @name, @contentType, @userId, @authorizationId, @agentStamp, @expiresAt, CAST(@draft AS jsonb))
            """;
        if (transaction is null)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        }
        else
        {
            await transaction.Connection!.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));
        }

        return new IssuedTransfer(token, expiresAt);
    }

    public async Task<ProjectTransferGrant?> FindAsync(ProjectTransferKind kind, string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<ProjectRow>(new CommandDefinition(
            """
            SELECT t.project_id AS projectId, t.attachment_id AS attachmentId, t.asset_draft::text AS assetDraft, t.name, t.content_type AS contentType,
                   t.user_id AS userId, t.agent_stamp AS agentStamp, t.expires_at AS expiresAt
            FROM transfer_token t
            JOIN app_user u ON u.id = t.user_id AND u.disabled_at IS NULL
            LEFT JOIN oauth_authorization a ON a.id = t.authorization_id
            WHERE t.token_hash = @hash AND t.kind = @kind AND t.used_at IS NULL AND t.revoked_at IS NULL AND t.expires_at > @now
              AND (t.authorization_id IS NULL OR (a.revoked_at IS NULL AND a.security_stamp = u.security_stamp))
            """,
            new { hash = StoreSecrets.Hash(token), kind = Wire(kind), now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return null;
        }

        var draft = row.AssetDraft is null ? null : JsonSerializer.Deserialize<DemoAssetDraft>(row.AssetDraft, DraftJson);
        return new ProjectTransferGrant(kind, row.ProjectId, row.AttachmentId, draft, row.Name, row.ContentType, row.UserId, row.AgentStamp, row.ExpiresAt);
    }

    private static JsonSerializerOptions DraftOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    private static string Wire(ProjectTransferKind kind) => kind switch
    {
        ProjectTransferKind.DemoAsset => "demoAsset",
        ProjectTransferKind.DemoAssetUpload => "demoAssetUpload",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static string Wire(TransferKind kind) => kind switch
    {
        TransferKind.Upload => "upload",
        TransferKind.Download => "download",
        TransferKind.Demo => "demo",
        TransferKind.DemoLogo => "demoLogo",
        TransferKind.AgentLog => "agentLog",
        TransferKind.Video => "video",
        TransferKind.VideoThumbnail => "videoThumbnail",
        TransferKind.MockupFrame => "mockupFrame",
        TransferKind.DesignFrame => "designFrame",
        TransferKind.DesignUpload => "designUpload",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
