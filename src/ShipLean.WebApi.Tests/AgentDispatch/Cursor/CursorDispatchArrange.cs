using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

// The one arrange for Cursor tests: a project of its own (Joel its admin, a repository), a cursor-cloud connection with its key
// encrypted the way the app saves it, an item, and a live session on it created by Joel. It runs on the class's one database and host.
// A fixture registers the doubles with Services(...) in its ConfigureTestServices, so the host calls the fake API on the fake clock.
internal sealed class CursorDispatchArrange
{
    public const string ApiKey = "crsr_test_key_0001";

    private CursorDispatchArrange(AgentDispatchArrange project, Guid connectionId, Guid itemId, Guid sessionId)
    {
        Project = project;
        ConnectionId = connectionId;
        ItemId = itemId;
        SessionId = sessionId;
    }

    public AgentDispatchArrange Project { get; }

    public Guid ConnectionId { get; }

    public Guid ItemId { get; }

    public Guid SessionId { get; }

    public static Guid CreatorId => SeedIds.Users.Joel;

    // Replaces the Cursor API and the clock in the host with the test's doubles. Pass the result as the fixture's ConfigureTestServices.
    public static Action<IServiceCollection> Services(FakeCursorApi api, FakeTimeProvider clock) => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<ICursorAgentsApi>(api));
        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));
    };

    public static async Task<CursorDispatchArrange> CreateAsync(
        NpgsqlConnection database, ApiClient api, IServiceProvider services, CursorConnectionSettings? settings = null, string state = "working")
    {
        var keys = services.GetRequiredService<CursorKeySecrets>();
        var secrets = services.GetRequiredService<AgentConnectionSecrets>();
        var project = await AgentDispatchArrange.CreateAsync(database, api, connection: false);
        var connectionId = Guid.NewGuid();
        await database.ExecuteAsync(
            """
            INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4,
                                          created_at, updated_at, cursor, api_key_protected, api_key_last4)
            VALUES (@id, 'cursor-cloud', @name, @origin, @secret, '0000', @hash, '0000', now(), now(), @cursor::jsonb, @protected, @last4)
            """,
            new
            {
                id = connectionId,
                secret = secrets.Protect(AgentConnectionSecrets.New()),
                name = $"Cursor {connectionId:N}",
                origin = (settings ?? new CursorConnectionSettings()).ApiOrigin,
                hash = RandomNumberGenerator.GetBytes(32),
                cursor = JsonSerializer.Serialize(settings ?? new CursorConnectionSettings(), JsonSerializerOptions.Web),
                @protected = keys.Protect(ApiKey),
                last4 = ApiKey[^4..],
            });
        await database.ExecuteAsync("UPDATE project SET agent_connection_id = @connectionId WHERE id = @id", new { id = project.Project.Id, connectionId });
        var item = await project.CreateItemAsync(api);
        var sessionId = Guid.NewGuid();
        await database.ExecuteAsync(
            """
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at)
            VALUES (@sessionId, @itemId, @connectionId, @state, 'https://github.com/ShipLean/ShipLean.git', 'develop', now(), @creator, now())
            """,
            new { sessionId, itemId = item.Id, connectionId, state, creator = SeedIds.Users.Joel });
        return new CursorDispatchArrange(project, connectionId, item.Id, sessionId);
    }
}
