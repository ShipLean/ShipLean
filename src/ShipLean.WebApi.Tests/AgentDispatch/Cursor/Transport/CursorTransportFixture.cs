using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

// The base of the Cursor transport tests: one host per class with the fake Cursor API and the shared clock, and the real CursorAgentTransport.
// A test class scripts the fake for the calls it cares about; the fake's calls are filtered by the session's agent id, so tests of one class do not see each other's.
internal abstract class CursorTransportFixture : ApiFixture
{
    protected const string AgentOrigin = "https://ship.example.com";
    protected const string Prompt = "<issue identifier=\"SHIP-1\">Do the thing</issue>";

    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    protected CursorDispatchArrange.Doubles Doubles { get; } = new(Start);

    protected override Action<IServiceCollection>? ConfigureTestServices => Doubles.Services;

    protected CursorAgentTransport Transport => Host.Services.GetServices<IAgentTransport>().OfType<CursorAgentTransport>().Single();

    protected static CursorConnectionSettings Settings(string? pool = null, string? model = null, bool autoCreatePr = true)
        => new(AgentOrigin: AgentOrigin, Pool: pool, DefaultModel: model, AutoCreatePr: autoCreatePr);

    protected async Task<CursorDispatchArrange> ArrangeAsync(
        CursorConnectionSettings? settings = null, string state = "working", string? externalAgentId = null, string? externalRunId = null)
    {
        await using var database = await OpenDatabaseAsync();
        return await CursorDispatchArrange.CreateAsync(
            database, Api, Host.Services, settings ?? Settings(), state, externalAgentId, externalRunId, externalRunId is null ? null : Doubles.Clock.GetUtcNow());
    }

    protected async Task<AgentConnection> ConnectionAsync(CursorDispatchArrange arranged)
        => (await Host.Services.GetRequiredService<IAgentConnections>().GetAsync(arranged.ConnectionId))!;

    protected static AgentDeliveryRow CreatedRow(CursorDispatchArrange arranged, string? promptContext = Prompt)
        => new(Guid.NewGuid(), arranged.SessionId, 1, "created",
            System.Text.Json.JsonSerializer.Serialize(new { action = "created", type = "AgentSessionEvent", promptContext }), 0, arranged.ConnectionId, "submitted");

    protected static AgentDeliveryRow CommentRow(CursorDispatchArrange arranged, string body = "Please use the new endpoint.", string? signal = null)
        => new(Guid.NewGuid(), arranged.SessionId, 2, "prompted",
            System.Text.Json.JsonSerializer.Serialize(new { action = "prompted", agentActivity = new { content = new { type = "prompt", body }, signal } }), 0, arranged.ConnectionId, "working");

    protected static string AgentIdOf(CursorDispatchArrange arranged) => $"bc-{arranged.SessionId}";

    protected IReadOnlyList<CursorApiCall> CallsFor(string method, string agentId) => [.. Doubles.Api.CallsTo(method).Where(c => c.Arguments.Count > 0 && ArgumentAgentId(c) == agentId)];

    protected IReadOnlyList<string> CallOrder(string agentId)
        => [.. Doubles.Api.Calls.Where(c => c.Method != nameof(ICursorAgentsApi.MintSubTokenAsync) && ArgumentAgentId(c) == agentId).Select(c => c.Method)];

    private static string? ArgumentAgentId(CursorApiCall call) => call.Arguments[0] switch
    {
        string id => id,
        CursorAgentCreate create => create.AgentId,
        _ => null,
    };

    protected async Task<(string? AgentId, string? RunId, string Urls)> SessionLinksAsync(CursorDispatchArrange arranged)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(string?, string?, string)>(
            "SELECT external_agent_id, external_run_id, external_urls::text FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
    }

    protected async Task<(string State, string? Reason)> SessionStateAsync(NpgsqlConnection database, CursorDispatchArrange arranged)
        => await database.QuerySingleAsync<(string, string?)>("SELECT state, end_reason FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
}
