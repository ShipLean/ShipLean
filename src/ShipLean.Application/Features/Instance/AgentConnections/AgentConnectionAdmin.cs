using Agoda.IoC.Core;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Instance.AgentConnections;

// What an instance admin does to connections (the caller is checked by [InstanceAdmin] on the controller). A signing secret
// goes in encrypted and a callback token as its hash; each comes out once, in the answer to the call that made it.
[RegisterPerRequest]
public sealed class AgentConnectionAdmin(NpgsqlDataSource dataSource, AgentConnectionSecrets secrets, CursorKeySecrets cursorKeys, ICursorAgentsApi cursorApi, ICurrentUser currentUser, TimeProvider clock)
{
    private const int MaxName = 80;
    private const int MaxUrl = 2000;

    public async Task<AgentConnectionIssuedDto> CreateAsync(AgentConnectionPut body, CancellationToken cancellationToken)
    {
        if (body?.Type == AgentConnectionTypes.CursorCloud)
        {
            return await CreateCursorAsync(body, cancellationToken);
        }
        if (body?.Type is not null && body.Type != AgentConnectionTypes.LinearCompatible)
        {
            throw ApiException.Validation($"The connection type must be {AgentConnectionTypes.LinearCompatible} or {AgentConnectionTypes.CursorCloud}.", "type");
        }
        var (name, url) = Check(body);
        var secret = AgentConnectionSecrets.New();
        var token = AgentConnectionSecrets.New();
        var id = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireFreeNameAsync(connection, name, null, cancellationToken);
        await WriteNamedAsync(connection, new CommandDefinition(
            """
            INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4,
                                          created_by, created_at, updated_by, updated_at)
            VALUES (@id, @type, @name, @url, @protected, @secretLast4, @tokenHash, @tokenLast4, @userId, @now, @userId, @now)
            """,
            new
            {
                id, type = AgentConnectionTypes.LinearCompatible, name, url, @protected = secrets.Protect(secret), secretLast4 = AgentConnectionSecrets.LastFour(secret),
                tokenHash = IAgentConnections.HashCallbackToken(token), tokenLast4 = AgentConnectionSecrets.LastFour(token), userId = currentUser.Id, now,
            },
            cancellationToken: cancellationToken));
        return new AgentConnectionIssuedDto(await ReadAsync(connection, id, cancellationToken), secret, token);
    }

    // A cursor-cloud connection: the settings as jsonb, the key encrypted, the API origin as receiver_url, and a generated signing secret and
    // callback token that nothing uses (the columns are NOT NULL). Neither is returned.
    private async Task<AgentConnectionIssuedDto> CreateCursorAsync(AgentConnectionPut body, CancellationToken cancellationToken)
    {
        var name = Name(body.Name);
        var settings = CursorConnectionRules.Settings(body.Cursor);
        var key = CursorConnectionRules.Key(body.ApiKey, required: true)!;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireFreeNameAsync(connection, name, null, cancellationToken);
        await RequireAcceptedKeyAsync(settings, key, cancellationToken);
        var secret = AgentConnectionSecrets.New();
        var token = AgentConnectionSecrets.New();
        var id = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        await WriteNamedAsync(connection, new CommandDefinition(
            """
            INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4,
                                          cursor, api_key_protected, api_key_last4, created_by, created_at, updated_by, updated_at)
            VALUES (@id, @type, @name, @url, @protected, @secretLast4, @tokenHash, @tokenLast4, @cursor::jsonb, @keyProtected, @keyLast4, @userId, @now, @userId, @now)
            """,
            new
            {
                id, type = AgentConnectionTypes.CursorCloud, name, url = settings.ApiOrigin, @protected = secrets.Protect(secret), secretLast4 = AgentConnectionSecrets.LastFour(secret),
                tokenHash = IAgentConnections.HashCallbackToken(token), tokenLast4 = AgentConnectionSecrets.LastFour(token),
                cursor = JsonSerializer.Serialize(settings, JsonSerializerOptions.Web), keyProtected = cursorKeys.Protect(key), keyLast4 = AgentConnectionSecrets.LastFour(key),
                userId = currentUser.Id, now,
            },
            cancellationToken: cancellationToken));
        return new AgentConnectionIssuedDto(await ReadAsync(connection, id, cancellationToken), null, null);
    }

    public async Task<AgentConnectionDto> UpdateAsync(Guid id, AgentConnectionPut body, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var current = await ReadAsync(connection, id, cancellationToken);
        if (current.Type == AgentConnectionTypes.CursorCloud)
        {
            return await UpdateCursorAsync(connection, current, body, cancellationToken);
        }
        if (body?.Type == AgentConnectionTypes.CursorCloud)
        {
            throw ApiException.Validation("A connection's type cannot change.", "type");
        }
        var (name, url) = Check(body);
        await RequireLiveAsync(connection, id, cancellationToken);
        await RequireFreeNameAsync(connection, name, id, cancellationToken);
        await WriteNamedAsync(connection, new CommandDefinition(
            "UPDATE agent_connection SET name = @name, receiver_url = @url, updated_by = @userId, updated_at = @now WHERE id = @id",
            new { id, name, url, userId = currentUser.Id, now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        return await ReadAsync(connection, id, cancellationToken);
    }

    // Edit a cursor-cloud connection: the settings and the API origin, and the key only when a new one is sent (null keeps the saved one).
    // A new key is checked against Cursor first; nothing is written when Cursor refuses it. An edit sends the whole cursor object (a missing one means
    // the defaults), and changing the API origin needs the key again, so the saved key is never sent to an address the admin has just chosen.
    private async Task<AgentConnectionDto> UpdateCursorAsync(NpgsqlConnection connection, AgentConnectionDto current, AgentConnectionPut? body, CancellationToken cancellationToken)
    {
        if (current.ArchivedAt is not null)
        {
            throw ApiException.Conflict("That connection is archived.");
        }
        var name = Name(body?.Name);
        var settings = CursorConnectionRules.Settings(body?.Cursor);
        var key = CursorConnectionRules.Key(body?.ApiKey, required: false);
        await RequireFreeNameAsync(connection, name, current.Id, cancellationToken);
        if (key is null && settings.ApiOrigin != current.ReceiverUrl)
        {
            throw ApiException.Validation("Enter the API key again to change the API origin.", "apiKey");
        }
        if (key is not null)
        {
            await RequireAcceptedKeyAsync(settings, key, cancellationToken);
        }
        await WriteNamedAsync(connection, new CommandDefinition(
            """
            UPDATE agent_connection
               SET name = @name, receiver_url = @url, cursor = @cursor::jsonb,
                   api_key_protected = COALESCE(@keyProtected, api_key_protected), api_key_last4 = COALESCE(@keyLast4, api_key_last4),
                   updated_by = @userId, updated_at = @now
             WHERE id = @id
            """,
            new
            {
                id = current.Id, name, url = settings.ApiOrigin, cursor = JsonSerializer.Serialize(settings, JsonSerializerOptions.Web),
                keyProtected = key is null ? null : cursorKeys.Protect(key), keyLast4 = key is null ? null : AgentConnectionSecrets.LastFour(key),
                userId = currentUser.Id, now = clock.GetUtcNow(),
            },
            cancellationToken: cancellationToken));
        return await ReadAsync(connection, current.Id, cancellationToken);
    }

    // Cursor lists its models only for a key it accepts, so listing them is the check. The key never appears in the error: the reasons are written here.
    private async Task RequireAcceptedKeyAsync(CursorConnectionSettings settings, string key, CancellationToken cancellationToken)
    {
        try
        {
            await cursorApi.ListModelsAsync(new CursorCall(settings.ApiOrigin, key), cancellationToken);
        }
        catch (CursorApiException refused) when (refused.Kind == CursorRefusalKind.Auth)
        {
            throw ApiException.Validation("Cursor refused this key: it has no agent scope. Create one with the agent scope in Cursor's team settings.", "apiKey");
        }
        catch (CursorApiException failed)
        {
            throw failed.Status is { } status
                ? ApiException.Validation($"Cursor could not check this key (it answered {status}). Try again in a moment.", "apiKey")
                : ApiException.Validation("Cursor could not be reached to check this key. Check the API origin, then try again.", "cursor.apiOrigin");
        }
    }

    public async Task<AgentConnectionIssuedDto> RegenerateSecretAsync(Guid id, CancellationToken cancellationToken)
    {
        var secret = AgentConnectionSecrets.New();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireLiveAsync(connection, id, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_connection SET signing_secret_protected = @protected, signing_secret_last4 = @last4, updated_by = @userId, updated_at = @now WHERE id = @id",
            new { id, @protected = secrets.Protect(secret), last4 = AgentConnectionSecrets.LastFour(secret), userId = currentUser.Id, now = clock.GetUtcNow() },
            cancellationToken: cancellationToken));
        return new AgentConnectionIssuedDto(await ReadAsync(connection, id, cancellationToken), secret, null);
    }

    public async Task<AgentConnectionIssuedDto> RegenerateTokenAsync(Guid id, CancellationToken cancellationToken)
    {
        var token = AgentConnectionSecrets.New();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireLiveAsync(connection, id, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_connection SET callback_token_hash = @hash, callback_token_last4 = @last4, updated_by = @userId, updated_at = @now WHERE id = @id",
            new { id, hash = IAgentConnections.HashCallbackToken(token), last4 = AgentConnectionSecrets.LastFour(token), userId = currentUser.Id, now = clock.GetUtcNow() },
            cancellationToken: cancellationToken));
        return new AgentConnectionIssuedDto(await ReadAsync(connection, id, cancellationToken), null, token);
    }

    // Archiving is permanent and idempotent. Projects that picked the connection keep the pointer (shown as archived) but can't dispatch.
    public async Task<AgentConnectionDto> ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var now = clock.GetUtcNow();
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_connection SET archived_at = @now, updated_by = @userId, updated_at = @now WHERE id = @id AND archived_at IS NULL",
            new { id, userId = currentUser.Id, now }, cancellationToken: cancellationToken));
        return await ReadAsync(connection, id, cancellationToken);
    }

    private static (string Name, string Url) Check(AgentConnectionPut? body) => (Name(body?.Name), ReceiverUrl(body?.ReceiverUrl));

    private static string Name(string? value)
    {
        var name = value?.Trim() ?? string.Empty;
        return name.Length == 0 || name.Length > MaxName || name.Any(char.IsControl)
            ? throw ApiException.Validation($"A connection needs a name of at most {MaxName} characters.", "name")
            : name;
    }

    // https, or http on localhost; no credentials or fragment.
    private static string ReceiverUrl(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        var ok = text.Length <= MaxUrl
            && Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && uri.UserInfo.Length == 0
            && uri.Fragment.Length == 0
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));
        return ok ? text : throw ApiException.Validation("The receiver URL must be an https address, or an http address on localhost, with no credentials.", "receiverUrl");
    }

    // The free-name check above can lose a race; the unique index then has the last word.
    private static async Task WriteNamedAsync(NpgsqlConnection connection, CommandDefinition command)
    {
        try
        {
            await connection.ExecuteAsync(command);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation && e.ConstraintName == "ux_agent_connection_name")
        {
            throw ApiException.Validation("Another connection already has that name.", "name");
        }
    }

    private static async Task RequireFreeNameAsync(NpgsqlConnection connection, string name, Guid? except, CancellationToken cancellationToken)
    {
        var taken = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM agent_connection WHERE lower(name) = lower(@name) AND archived_at IS NULL AND id IS DISTINCT FROM @except)",
            new { name, except }, cancellationToken: cancellationToken));
        if (taken)
        {
            throw ApiException.Validation("Another connection already has that name.", "name");
        }
    }

    private static async Task RequireLiveAsync(NpgsqlConnection connection, Guid id, CancellationToken cancellationToken)
    {
        var current = await ReadAsync(connection, id, cancellationToken);
        if (current.ArchivedAt is not null)
        {
            throw ApiException.Conflict("That connection is archived.");
        }
    }

    private static async Task<AgentConnectionDto> ReadAsync(NpgsqlConnection connection, Guid id, CancellationToken cancellationToken)
    {
        var row = await connection.QuerySingleOrDefaultAsync<AgentConnectionRow>(new CommandDefinition(
            $"SELECT {AgentConnectionRow.Columns} FROM agent_connection WHERE id = @id", new { id }, cancellationToken: cancellationToken));
        return row?.ToDto() ?? throw ApiException.NotFound("There is no such agent connection.");
    }
}
