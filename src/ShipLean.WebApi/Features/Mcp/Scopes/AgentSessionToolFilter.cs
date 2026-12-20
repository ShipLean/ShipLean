using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Scopes;

// What a session token (shl_as_...) may do on /mcp: only the tools in AgentSessionTools.Allowed, and only to the session's item and its
// children. Every item the call names is resolved through ItemResolver (so an unknown or inaccessible key is the usual not_found) and must be
// the session's item or a child of it; the keys are read from the arguments the tool will bind, wherever they sit in them (the item, key and
// feature arguments, and the same names inside each entry of a batch), so one foreign key refuses the whole call before anything is written.
// A call with no session token passes through untouched; one whose principal carries the session claim but has no session context is refused. It sits after the payload filter (a payload can fill the item argument) and
// before the scope filter, as ToolErrorServices chains it; a refusal is an ApiException the error filter turns into the forbidden tool error.
// tools/list may still list every tool.
public static class AgentSessionToolFilter
{
    private static readonly HashSet<string> ItemArguments = new(["item", "key", "feature"], StringComparer.OrdinalIgnoreCase);

    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Apply(McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        => async (request, cancellationToken) =>
        {
            var session = request.Services?.GetService<ICurrentRequest>()?.Items?[AgentClaims.SessionItemKey] as AgentSessionTokenIdentity;
            var claimed = request.User?.HasClaim(claim => claim.Type == AgentClaims.SessionClaim) == true;
            if (session is null)
            {
                // Fails closed: a principal that carries the session claim but has no session context is never let through as an ordinary caller.
                if (claimed)
                {
                    Refuse(request, request.Params?.Name ?? string.Empty, "the session context is missing");
                }

                return await next(request, cancellationToken);
            }

            if (!claimed || request.User!.FindFirst(AgentClaims.SessionClaim)?.Value != session.SessionId.ToString())
            {
                Refuse(request, request.Params?.Name ?? string.Empty, "the principal does not carry this session");
            }

            var tool = request.Params?.Name ?? string.Empty;
            if (!AgentSessionTools.Allowed.Contains(tool))
            {
                Refuse(request, tool, "the tool is not one a session token may call");
            }

            var resolver = request.Services!.GetRequiredService<ItemResolver>();
            var dataSource = request.Services!.GetRequiredService<NpgsqlDataSource>();
            foreach (var key in KeysIn(request.Params?.Arguments))
            {
                var resolved = await resolver.ResolveAsync(key, ProjectRole.Member, cancellationToken: cancellationToken);
                if (resolved.Id != session.WorkItemId && !await IsChildAsync(dataSource, resolved.Id, session.WorkItemId, cancellationToken))
                {
                    Refuse(request, tool, "the item is not the session's item or one of its children");
                }
            }

            return await next(request, cancellationToken);
        };

    private static void Refuse(RequestContext<CallToolRequestParams> request, string tool, string reason)
    {
        request.Services?.GetService<ILoggerFactory>()?.CreateLogger(typeof(AgentSessionToolFilter))
            .LogWarning("Refused session token call {Tool}: {Reason}.", tool, reason);
        throw ApiException.Forbidden("A session token can only use its own item and its children, with the tools an agent reports through.");
    }

    private static async Task<bool> IsChildAsync(NpgsqlDataSource dataSource, Guid itemId, Guid parentId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM work_item WHERE id = @itemId AND parent_id = @parentId)", new { itemId, parentId }, cancellationToken: cancellationToken));
    }

    // Every value of an item argument, at any depth. A value that is not a string cannot be checked, so it is refused as a key nobody has.
    private static IEnumerable<string> KeysIn(IDictionary<string, JsonElement>? arguments)
        => arguments is null ? [] : arguments.SelectMany(argument => KeysIn(argument.Key, argument.Value));

    private static IEnumerable<string> KeysIn(string name, JsonElement value)
    {
        if (ItemArguments.Contains(name) && value.ValueKind != JsonValueKind.Null)
        {
            yield return value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
            yield break;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var key in value.EnumerateObject().SelectMany(property => KeysIn(property.Name, property.Value)))
                {
                    yield return key;
                }

                break;
            case JsonValueKind.Array:
                foreach (var key in value.EnumerateArray().SelectMany(entry => KeysIn(name, entry)))
                {
                    yield return key;
                }

                break;
        }
    }
}
