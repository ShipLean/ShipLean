using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.AgentDispatch.RunLogs;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Tools.Agents;

[McpServerToolType]
internal sealed class AttachRunLogTool(AgentSessionRunLogs runLogs, ICurrentRequest request)
{
    [McpServerTool(Name = "attach_run_log"), McpScope(McpScopes.Write)]
    [Description("Attach the last lines of your own output as this agent session's run log, so a person can see why a run went wrong. Only for an agent that reached ShipLean with its session token. Plain text, at most 1 MB.")]
    public async Task<CallToolResult> AttachRunLog(
        [Description("The text of the log.")] string log,
        CancellationToken cancellationToken = default)
    {
        var session = request.Items?[AgentClaims.SessionItemKey] as AgentSessionTokenIdentity
            ?? throw ApiException.Forbidden("Only an agent holding a session token can attach a run log.");
        await runLogs.StoreAsync(session, log ?? string.Empty, cancellationToken);
        return McpToolResult.Of(JsonSerializer.SerializeToElement(new { attached = true }), "The run log is attached.");
    }
}
