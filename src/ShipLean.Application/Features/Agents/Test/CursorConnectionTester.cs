using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.Agents.Test;

// Test connection for a cursor-cloud connection: list the models with the saved key, then (service-account only) mint a sub-token for the admin's
// own email, so a key without the agent scope, or an admin who is not on the Cursor team, shows up here and not on the first session.
// Reached is true only when every step passed; a refusal is a result (Reached false, the status Cursor answered, a plain reason), not an error.
// The reasons are written here and never echo Cursor's body, so the key cannot come back through them.
public sealed class CursorConnectionTester(ICursorAgentsApi api, NpgsqlDataSource dataSource, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<AgentConnectionTestDto> TestAsync(AgentConnection agent, CancellationToken cancellationToken)
    {
        var settings = agent.Cursor ?? throw new InvalidOperationException($"{agent} is not a cursor-cloud connection.");
        var key = agent.ApiKey ?? throw new InvalidOperationException($"{agent} has no Cursor API key.");
        var call = new CursorCall(settings.ApiOrigin, key);
        var started = time.GetTimestamp();
        try
        {
            await api.ListModelsAsync(call, cancellationToken);
        }
        catch (CursorApiException refused)
        {
            return Failed(refused, started, refused.Kind == CursorRefusalKind.Auth
                ? "Cursor refused the connection's key. Use an API key from your Cursor team that has the agent scope."
                : Unanswered(refused, "list its models"));
        }
        if (settings.Auth == CursorAuthModes.ServiceAccount)
        {
            var email = await ReadEmailAsync(cancellationToken);
            try
            {
                await api.MintSubTokenAsync(call, email, cancellationToken);
            }
            catch (CursorApiException refused)
            {
                return Failed(refused, started, refused.Kind is CursorRefusalKind.Auth or CursorRefusalKind.Other
                    ? $"Cursor refused a token for {email}: they must be an active member of the Cursor team, and the key must have the agent scope."
                    : Unanswered(refused, "mint a token for you"));
            }
        }
        return new AgentConnectionTestDto(true, 200, null, Elapsed(started));
    }

    private static string Unanswered(CursorApiException failed, string step)
        => failed.Status is { } status ? $"Cursor answered {status} when asked to {step}. Try again in a moment." : $"Cursor could not be reached to {step}. Check the API origin.";

    private AgentConnectionTestDto Failed(CursorApiException failed, long started, string reason) => new(false, failed.Status, reason, Elapsed(started));

    private int Elapsed(long started) => (int)time.GetElapsedTime(started).TotalMilliseconds;

    private async Task<string> ReadEmailAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<string>(new CommandDefinition("SELECT email FROM app_user WHERE id = @id", new { id = currentUser.Id }, cancellationToken: cancellationToken));
    }
}
