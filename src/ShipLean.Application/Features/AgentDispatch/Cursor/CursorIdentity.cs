using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Who a Cursor call runs as. A service-account connection mints a sub-token for the session's creator (by email) with the connection's
// key and keeps it per connection and person until 5 minutes before it expires. A shared-key connection never mints.
public sealed class CursorIdentity(ICursorAgentsApi api, NpgsqlDataSource dataSource, TimeProvider time) : ICursorIdentity
{
    public static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(5);

    // Keyed by a hash of the key too, so rotating a connection's key never reuses a sub-token the old key minted.
    private readonly ConcurrentDictionary<(Guid ConnectionId, Guid CreatorId, string KeyHash), CursorSubToken> _cache = new();

    public async Task<string> BearerForAsync(AgentConnection connection, Guid creatorId, CancellationToken ct = default)
    {
        var settings = connection.Cursor ?? throw new InvalidOperationException($"{connection} is not a cursor-cloud connection.");
        var key = connection.ApiKey ?? throw new InvalidOperationException($"{connection} has no Cursor API key.");
        if (settings.Auth == CursorAuthModes.SharedKey)
        {
            return key;
        }

        var cacheKey = (connection.Id, creatorId, KeyHash(key));
        if (_cache.TryGetValue(cacheKey, out var cached) && time.GetUtcNow() < cached.ExpiresAt - RefreshBefore)
        {
            return cached.Token;
        }

        var minted = await MintAsync(new CursorCall(settings.ApiOrigin, key), creatorId, ct);
        _cache[cacheKey] = minted;
        return minted.Token;
    }

    public Task InvalidateAsync(Guid connectionId, Guid creatorId)
    {
        foreach (var cached in _cache.Keys.Where(k => k.ConnectionId == connectionId && k.CreatorId == creatorId))
        {
            _cache.TryRemove(cached, out _);
        }

        return Task.CompletedTask;
    }

    private static string KeyHash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private async Task<CursorSubToken> MintAsync(CursorCall call, Guid creatorId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var email = await connection.QuerySingleAsync<string>(new CommandDefinition("SELECT email FROM app_user WHERE id = @creatorId", new { creatorId }, cancellationToken: ct));
        try
        {
            return await api.MintSubTokenAsync(call, email, ct);
        }
        catch (CursorApiException refused) when (refused.Kind is CursorRefusalKind.Auth or CursorRefusalKind.Other)
        {
            throw new CursorIdentityException($"{email} must be an active member of the Cursor team, and the connection's key must have the agent scope.", refused);
        }
    }
}
