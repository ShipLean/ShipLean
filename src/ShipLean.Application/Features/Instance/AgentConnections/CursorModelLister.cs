using Agoda.IoC.Core;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Instance.AgentConnections;

// The models Cursor offers a connection's saved key, for the connection form's model picker. Only a live cursor-cloud connection has any:
// a relay, an archived connection or an unknown id is a 404.
[RegisterPerRequest]
public sealed class CursorModelLister(IAgentConnections connections, ICursorAgentsApi cursorApi)
{
    public async Task<IReadOnlyList<CursorModelDto>> ListAsync(Guid id, CancellationToken cancellationToken)
    {
        var connection = await connections.GetAsync(id, cancellationToken);
        if (connection is not { Type: AgentConnectionTypes.CursorCloud, ArchivedAt: null, Cursor: { } settings, ApiKey: { } key })
        {
            throw ApiException.NotFound("There is no such Cursor connection.");
        }
        try
        {
            var models = await cursorApi.ListModelsAsync(new CursorCall(settings.ApiOrigin, key), cancellationToken);
            return [.. models.Select(m => new CursorModelDto(m.Id, m.Name))];
        }
        catch (CursorApiException failed)
        {
            throw ApiException.Validation(
                failed.Kind == CursorRefusalKind.Auth
                    ? "Cursor refused the connection's key. Enter the key again."
                    : "Cursor could not list its models right now. Try again in a moment.");
        }
    }
}
