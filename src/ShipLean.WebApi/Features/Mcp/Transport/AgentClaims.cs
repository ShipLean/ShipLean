using System.Security.Claims;
using ShipLean.Contracts.Agents;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.WebApi.Features.Mcp.Transport;

// The claims of an agent's principal. NameIdentifier is the user id exactly as for a cookie user, so ICurrentUser reads it
// the same way; the scopes and the authorization ride along for the gate.
public static class AgentClaims
{
    public const string ScopeClaim = "shiplean:scope";
    // Present only on a session token's principal, holding the session id: the tool filter reads it, so a call that carries it can never
    // pass as an ordinary gateway call if the request items are missing.
    public const string SessionClaim = "shiplean:agent-session";
    public const string AuthorizationClaim = "shiplean:agent-authorization";

    // The request item that holds the AgentSessionTokenIdentity of a request made with a session token.
    public const string SessionItemKey = "shiplean.mcp.agent-session";

    public static ClaimsPrincipal For(AgentPrincipal agent)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, agent.UserId.ToString()),
            new(AuthorizationClaim, agent.AuthorizationId.ToString()),
        ];
        claims.AddRange(agent.Scopes.Order(StringComparer.Ordinal).Select(scope => new Claim(ScopeClaim, scope)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AgentPolicy.Scheme));
    }

    // A caller who arrived through the gateway email header: the person, with every tool, and no agent authorization.
    public static ClaimsPrincipal ForGateway(Guid userId)
    {
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ScopeClaim, McpScopes.Read),
            new(ScopeClaim, McpScopes.Write),
            new(ScopeClaim, McpScopes.Plan),
        ];
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AgentPolicy.Scheme));
    }

    // A session token's caller: the person who started the session, with the scopes it was granted and no agent authorization (a session
    // token is not an OAuth grant). The tools it may call and the items it may touch are limited by AgentSessionToolFilter, not by scope.
    public static ClaimsPrincipal ForSession(Guid userId, Guid sessionId, IEnumerable<string> scopes)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, userId.ToString()), new(SessionClaim, sessionId.ToString())];
        claims.AddRange(scopes.Order(StringComparer.Ordinal).Select(scope => new Claim(ScopeClaim, scope)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AgentPolicy.Scheme));
    }

    public static IReadOnlyList<string> ScopesOf(ClaimsPrincipal user)
        => user.FindAll(ScopeClaim).Select(claim => claim.Value).ToList();
}
