using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Stores what a Cursor run used on its session (agent_session.usage, D9) when the run has ended. Writing it again overwrites with the same
// numbers, so a run read twice stores once. Inspection's Cost view reads telemetry and does not see this. A usage Cursor will not give is logged,
// never thrown: the run's end does not wait on its cost.
public sealed class CursorUsageWriter(ICursorAgentsApi api, NpgsqlDataSource dataSource, ILogger<CursorUsageWriter> logger)
{
    private const string Store = "UPDATE agent_session SET usage = @usage::jsonb WHERE id = @sessionId AND external_run_id = @runId";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task StoreAsync(CursorCall call, Guid sessionId, string agentId, string runId, CancellationToken cancellationToken)
    {
        CursorUsage used;
        try
        {
            used = await api.GetUsageAsync(call, agentId, runId, cancellationToken);
        }
        catch (CursorApiException refused)
        {
            logger.LogWarning(refused, "Cursor gave no usage for the run of agent session {SessionId}", sessionId);
            return;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            Store,
            new { sessionId, runId, usage = JsonSerializer.Serialize(new AgentUsageDto(used.InputTokens, used.OutputTokens, used.CostUsd), Json) },
            cancellationToken: cancellationToken));
    }
}
