using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Tours;

namespace ShipLean.Application.Features.Tours;

// Tours are always on; what was seen is the user's `tours` preference. TourServices is its only registration.
public sealed class TourState(NpgsqlDataSource dataSource) : ITourState
{
    public async Task<ToursDto> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var json = await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT json::text FROM user_preference WHERE user_id = @user AND key = 'tours'", new { user = userId }, cancellationToken: cancellationToken));
        var seen = json is null ? null : JsonSerializer.Deserialize<Dictionary<string, int>>(json);
        return new ToursDto(Enabled: true, seen ?? []);
    }
}
