using System.Security.Claims;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.LocalEnvironment;
using ShipLean.LocalEnvironment.Hosting;

namespace ShipLean.LocalHost;

// The sample agent connection of a fresh local copy, set on SHIP. It is made here and not by the seed because its secret is
// encrypted with each host's own key. It goes through the app's own service, signed in as the local account.
internal static class LocalAgentConnection
{
    private const string Name = "Coding agent";

    // An address reserved for examples, so nothing could ever be delivered anywhere.
    private static readonly string ReceiverUrl = new UriBuilder(Uri.UriSchemeHttps, "agent.example.com").Uri.AbsoluteUri;

    public static async Task AddToShipAsync(AppHost app)
    {
        await using var connection = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(app.Stopping);
        var userId = await connection.QuerySingleAsync<Guid>(new CommandDefinition(
            "SELECT id FROM app_user WHERE email = @email", new { email = LocalSignIn.Email }, cancellationToken: app.Stopping));
        await using var scope = app.Services.CreateAsyncScope();
        var request = scope.ServiceProvider.GetRequiredService<ICurrentRequest>();
        using var actor = request.ActAs(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], nameof(LocalAgentConnection))));
        var issued = await scope.ServiceProvider.GetRequiredService<AgentConnectionAdmin>().CreateAsync(new AgentConnectionPut(Name, ReceiverUrl), app.Stopping);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE project SET agent_connection_id = @id WHERE key = 'SHIP'", new { id = issued.Connection.Id }, cancellationToken: app.Stopping));
    }
}
