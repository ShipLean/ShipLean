using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Users;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.WebApi.Features.Mcp.Transport;

// The only way into /mcp. A request is refused when its Origin is not the server's own (403), and when its bearer is missing,
// unknown, expired, revoked, for another audience or for a disabled user (401; 429 once its network has failed too many
// lookups in a minute, but only for a bad token: a valid one always gets in). The token is checked on every request (IAgentTokens), and never logged. On
// success the principal is the token's user, with the granted scopes as claims, and the request's agent is set.
//
// When SHIPLEAN_MCP_GATEWAY_EMAIL_HEADER is set and the request carries that header, it is the person and any bearer is
// ignored (it is the gateway's third-party token, not a ShipLean one): found or created by email (no name, so a new user's
// name is the part before @ and a later call does not rename them), with every scope and no agent. A blank, repeated or
// unusable email header counts as no header.
//
// When SHIPLEAN_MCP_GATEWAY_AGENT_HEADER and SHIPLEAN_MCP_GATEWAY_AGENTS are set, a single mapped agent name in that header
// is that agent's person (with AgentIdentity(name, mcp-gateway, true) on the request). An unmapped, blank or repeated agent
// header is refused (403) and never falls back to the bearer. With no agent header, a valid bearer still works.
public sealed class AgentBearerHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAgentTokens tokens,
    AgentBaseUrl baseUrl,
    AgentFailureLimiter limiter,
    McpGatewaySettings gateway,
    IUserDirectory directory,
    IAgentSessionTokens sessionTokens,
    IAgentSessionActivity sessionActivity)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string RefusalItem = "shiplean.mcp.refusal";
    private const string BearerPrefix = "Bearer ";

    private enum Refusal
    {
        Foreign,
        Gateway,
        TooManyFailures,
        BadToken,
    }

    private AgentAddresses? _addresses;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var addresses = await AddressesAsync();
        if (Request.Headers.TryGetValue(HeaderNames.Origin, out var origin) && !addresses.IsOwnOrigin(origin.ToString()))
        {
            Context.Items[RefusalItem] = Refusal.Foreign;
            return AuthenticateResult.Fail("Foreign origin.");
        }

        // The gateway's email header wins over any bearer: a gateway forwards its own identity provider's token, which is not ours.
        if (gateway.EmailHeader is { } emailHeaderName && EmailFrom(emailHeaderName) is { } email)
        {
            return await AuthenticateGatewayAsync(email, agent: null);
        }

        if (gateway.AgentMappingEnabled)
        {
            var agentHeader = MappedAgentFrom(gateway.AgentHeader!);
            switch (agentHeader.Kind)
            {
                case AgentHeaderKind.Mapped:
                    return await AuthenticateGatewayAsync(agentHeader.Email, new AgentIdentity(agentHeader.Name, "mcp-gateway", true));
                case AgentHeaderKind.Refused:
                    Context.Items[RefusalItem] = Refusal.Gateway;
                    return AuthenticateResult.Fail("Gateway agent refused.");
                case AgentHeaderKind.Absent:
                    break;
            }
        }

        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase) && header[BearerPrefix.Length..].Trim() is { Length: > 0 } bearer)
        {
            return await AuthenticateBearerAsync(addresses, bearer);
        }

        return AuthenticateResult.NoResult();
    }

    private async Task<AuthenticateResult> AuthenticateBearerAsync(AgentAddresses addresses, string bearer)
    {
        if (bearer.StartsWith(AgentSessionTools.TokenPrefix, StringComparison.Ordinal))
        {
            return await AuthenticateSessionAsync(bearer);
        }

        var agent = await tokens.ValidateAsync(bearer, addresses.Resource, Context.RequestAborted);
        if (agent is null)
        {
            Context.Items[RefusalItem] = limiter.TryRecordFailure(Context.Connection.RemoteIpAddress) ? Refusal.BadToken : Refusal.TooManyFailures;
            return AuthenticateResult.Fail("Invalid token.");
        }

        Context.Items[RequestCurrentAgent.ItemKey] = new AgentIdentity(agent.ClientName, agent.ClientHost, agent.Verified);
        Context.Items[RequestConnectedAgent.SignalsItemKey] = SignalsFor(agent.McpClientName, agent.ClientName);
        return AuthenticateResult.Success(new AuthenticationTicket(AgentClaims.For(agent), Scheme.Name));
    }

    // A session token (shl_as_...) is the person who started the session while that session is live: read and write, no plan, no agent
    // authorization, stamped with the connection's name. Which tools it may call and which items it may touch is AgentSessionToolFilter's.
    // Every request with one counts as the agent speaking: it sets agent_contacted_at once and moves the session's last activity, so an
    // agent that is reporting is never swept stale. An unknown token and one of an ended or stale session are refused alike (401).
    private async Task<AuthenticateResult> AuthenticateSessionAsync(string bearer)
    {
        var session = await sessionTokens.FindLiveAsync(bearer, Context.RequestAborted);
        if (session is null)
        {
            Context.Items[RefusalItem] = limiter.TryRecordFailure(Context.Connection.RemoteIpAddress) ? Refusal.BadToken : Refusal.TooManyFailures;
            return AuthenticateResult.Fail("Invalid token.");
        }

        // The creator must still be an active person in the session's project, as for any other bearer: a disabled or removed creator's token
        // is refused like an unknown one, before it marks contact or moves activity.
        if (!await sessionActivity.CreatorMayActAsync(session.CreatorId, session.ProjectId, Context.RequestAborted))
        {
            Context.Items[RefusalItem] = limiter.TryRecordFailure(Context.Connection.RemoteIpAddress) ? Refusal.BadToken : Refusal.TooManyFailures;
            return AuthenticateResult.Fail("Creator can no longer act.");
        }

        await sessionTokens.MarkContactedAsync(session.SessionId, Context.RequestAborted);
        await sessionActivity.TouchAsync(session.SessionId, Context.RequestAborted);
        Context.Items[AgentClaims.SessionItemKey] = session;
        Context.Items[RequestCurrentAgent.ItemKey] = new AgentIdentity(session.ConnectionName, AgentConnectionTypes.CursorCloud, true);
        Context.Items[RequestConnectedAgent.SignalsItemKey] = SignalsFor(null, session.ConnectionName);
        return AuthenticateResult.Success(new AuthenticationTicket(AgentClaims.ForSession(session.CreatorId, session.SessionId, [McpScopes.Read, McpScopes.Write]), Scheme.Name));
    }

    // The gateway header is the person: the setting names it and the request carries a single usable value.
    private async Task<AuthenticateResult> AuthenticateGatewayAsync(string email, AgentIdentity? agent)
    {
        var user = await directory.FindOrCreateAsync(email, null, Context.RequestAborted);
        if (user.Status == UserStatus.Disabled)
        {
            Logger.LogInformation("MCP gateway refused user {UserId}: the account is disabled", user.Id);
            if (agent is not null)
            {
                Context.Items[RefusalItem] = Refusal.Gateway;
            }
            return AuthenticateResult.Fail("Disabled user.");
        }

        if (agent is not null)
        {
            Context.Items[RequestCurrentAgent.ItemKey] = agent;
        }

        Context.Items[RequestConnectedAgent.SignalsItemKey] = SignalsFor(null, agent?.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(AgentClaims.ForGateway(user.Id), Scheme.Name));
    }

    // The self-reported signals of this request, for picking prompt sections and labels only (never access).
    private AgentSignals SignalsFor(string? mcpClientName, string? oAuthClientName)
        => new(mcpClientName, Request.Headers["originator"].FirstOrDefault(), Request.Headers.UserAgent.FirstOrDefault(), oAuthClientName);

    // The header's one usable email, or null when it is absent, blank, repeated or not an email. The value is never logged.
    private string? EmailFrom(string headerName)
    {
        var values = Request.Headers[headerName];
        if (values.Count == 0)
        {
            return null;
        }
        if (values.Count != 1 || values[0]?.Trim() is not { Length: > 0 } raw)
        {
            Logger.LogWarning("MCP gateway ignored the {Header} header: it was blank or sent more than once.", headerName);
            return null;
        }
        if (IdentityInput.Email(raw) is not { } email)
        {
            Logger.LogWarning("MCP gateway ignored the {Header} header: it is not a usable email.", headerName);
            return null;
        }
        return email;
    }

    private enum AgentHeaderKind
    {
        Absent,
        Refused,
        Mapped,
    }

    private readonly record struct AgentHeaderLookup(AgentHeaderKind Kind, string Name, string Email);

    // A single mapped agent name from the gateway agent header, or absent when the header is not set, or refused.
    private AgentHeaderLookup MappedAgentFrom(string headerName)
    {
        var values = Request.Headers[headerName];
        if (values.Count == 0)
        {
            return new AgentHeaderLookup(AgentHeaderKind.Absent, "", "");
        }
        if (values.Count != 1 || values[0]?.Trim() is not { Length: > 0 } raw)
        {
            Logger.LogWarning("MCP gateway refused the {Header} header: it was blank or sent more than once.", headerName);
            return new AgentHeaderLookup(AgentHeaderKind.Refused, "", "");
        }
        if (!gateway.Agents.TryGetValue(raw, out var email))
        {
            Logger.LogWarning("MCP gateway refused the {Header} header: {Agent} is not a mapped agent.", headerName, raw);
            return new AgentHeaderLookup(AgentHeaderKind.Refused, "", "");
        }
        return new AgentHeaderLookup(AgentHeaderKind.Mapped, raw, email);
    }

    // A refused agent never sees a redirect: 403 for a foreign origin, 429 for a blocked address, otherwise 401 with the
    // resource metadata and the scopes a first connection asks for (read and write; plan comes by step-up).
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var refusal = Context.Items[RefusalItem] as Refusal?;
        switch (refusal)
        {
            case Refusal.Foreign:
                await WriteAsync(StatusCodes.Status403Forbidden, ApiException.Forbidden("This request came from another origin."));
                return;
            case Refusal.Gateway:
                await WriteAsync(StatusCodes.Status403Forbidden, ApiException.Forbidden("This gateway agent is not allowed."));
                return;
            case Refusal.TooManyFailures:
                Response.Headers.RetryAfter = "60";
                await WriteAsync(StatusCodes.Status429TooManyRequests, ApiException.RateLimited("Too many failed attempts. Wait a minute and try again."));
                return;
        }

        var addresses = await AddressesAsync();
        var challenge = $"Bearer realm=\"shiplean\", resource_metadata=\"{addresses.ResourceMetadataUrl}\", scope=\"{McpScopes.Read} {McpScopes.Write}\"";
        if (refusal == Refusal.BadToken)
        {
            challenge += ", error=\"invalid_token\"";
        }
        Response.Headers.Append(HeaderNames.WWWAuthenticate, challenge);
        await WriteAsync(StatusCodes.Status401Unauthorized, ApiException.Unauthorized("Connect this agent to ShipLean again."));
    }

    private Task WriteAsync(int status, ApiException error)
    {
        Response.StatusCode = status;
        return Response.WriteAsJsonAsync(error.ToApiError(), JsonSerializerOptions.Web, Context.RequestAborted);
    }

    private async Task<AgentAddresses> AddressesAsync()
        => _addresses ??= await baseUrl.ReadAsync(Request, Context.RequestAborted);
}
