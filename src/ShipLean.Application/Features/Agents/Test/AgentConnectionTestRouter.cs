using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Agents.Test;

// The one IAgentConnectionTester: a cursor-cloud connection goes to CursorConnectionTester, every other type to the signed ping.
public sealed class AgentConnectionTestRouter(IAgentConnections connections, AgentConnectionTester ping, CursorConnectionTester cursor) : IAgentConnectionTester
{
    public async Task<AgentConnectionTestDto> TestAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        var agent = await connections.GetAsync(connectionId, cancellationToken) ?? throw ApiException.NotFound("That agent connection doesn't exist.");
        if (agent.Type != AgentConnectionTypes.CursorCloud)
        {
            return await ping.TestAsync(connectionId, cancellationToken);
        }
        if (agent.ArchivedAt is not null)
        {
            throw ApiException.Validation("That agent connection is archived. Restore it before you test it.");
        }
        return await cursor.TestAsync(agent, cancellationToken);
    }
}
