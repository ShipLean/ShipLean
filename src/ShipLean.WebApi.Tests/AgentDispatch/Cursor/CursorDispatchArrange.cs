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

    // The doubles a Cursor fixture shares with its host: one clock, and a fake Cursor API that reads that clock (so sub-token expiry follows
    // the test's clock). Pass Services as the fixture's ConfigureTestServices.
    public sealed class Doubles
    {
        public Doubles(DateTimeOffset start)
        {
            Clock = new FakeTimeProvider(start);
            Api = new FakeCursorApi(clock: Clock);
        }

        public FakeTimeProvider Clock { get; }

        public FakeCursorApi Api { get; }

        public Action<IServiceCollection> Services => services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ICursorAgentsApi>(Api));
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
        };
    }

    public static async Task<CursorDispatchArrange> CreateAsync(
        NpgsqlConnection database, ApiClient api, IServiceProvider services, CursorConnectionSettings? settings = null, string state = "working",
        string? externalAgentId = null, string? externalRunId = null, DateTimeOffset? runStartedAt = null, bool queueCreated = false)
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
        if (externalAgentId is not null || externalRunId is not null || runStartedAt is not null)
        {
            await database.ExecuteAsync(
                "UPDATE agent_session SET external_agent_id = @externalAgentId, external_run_id = @externalRunId, run_started_at = @runStartedAt WHERE id = @sessionId",
                new { sessionId, externalAgentId, externalRunId, runStartedAt });
        }

        if (queueCreated)
        {
            // Due since the epoch, so a pass on any clock sends it. The body is the payload without the webhook fields; a transport double ignores it.
            await database.ExecuteAsync(
                """
                INSERT INTO agent_delivery (id, session_id, seq, action, body, attempts, next_attempt_at, status, created_at)
                VALUES (@id, @sessionId, 1, 'created', '{"action":"created","type":"AgentSessionEvent"}'::jsonb, 0, to_timestamp(0), 'pending', now())
                """,
                new { id = Guid.NewGuid(), sessionId });
        }

        return new CursorDispatchArrange(project, connectionId, item.Id, sessionId);
    }
}
