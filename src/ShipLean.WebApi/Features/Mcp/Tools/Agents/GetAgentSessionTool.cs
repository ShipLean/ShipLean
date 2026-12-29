using System.ComponentModel;
using ShipLean.Application.Features.Mcp.Agents;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Orient;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Agents;

[McpServerToolType]
internal sealed class GetAgentSessionTool(ItemResolver items, AgentSessionMcpReads reads, AgentSessionDetailReader details, ICurrentUser currentUser, IAgentAddresses addresses, IProjectAccess access, IStateLockReads stateLocks)
{
    private const int DefaultLimit = 50;
    private const int MaxLimit = 100;
    private const string SessionNotFound = "No agent session with that id was found.";

    private static bool IsLive(string state) => state is "submitted" or "working" or "inputRequired";

    [McpServerTool(Name = "get_agent_session"), McpScope(McpScopes.Read)]
    [Description("One agent session of a work item or of a ritual: how it ended (end_reason, end_text and, for those who may see it, end_detail), its activities newest first, its delivery attempts and its run log. Pass exactly one of session (the id from get_work_item's agent_sessions, or a ritual run's session) or item (a key, like SHIP-123: its newest session). A ritual's session has no item: session.item is absent and session.ritual is the ritual's name.")]
    public async Task<CallToolResult> GetAgentSessionAsync(
        [Description("The session id.")] string? session = null,
        [Description("A work item key, like SHIP-123: reads that item's newest session.")] string? item = null,
        [Description("The next_before of a previous call, to read older activities.")] string? before = null,
        [Description("How many activities to return: default 50, at most 100.")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(session) == string.IsNullOrWhiteSpace(item))
        {
            throw ApiException.Validation("Pass exactly one of session or item.", string.IsNullOrWhiteSpace(session) ? "item" : "session");
        }

        Guid? sessionId = null;
        var itemKey = item;
        if (!string.IsNullOrWhiteSpace(session))
        {
            if (!Guid.TryParse(session, out var parsed))
            {
                throw ApiException.Validation("session must be a session id, a uuid.", "session");
            }

            sessionId = parsed;
            if (await reads.RitualOfAsync(parsed, cancellationToken) is { } ritual)
            {
                return await ReadRitualSessionAsync(ritual, parsed, before, limit, cancellationToken);
            }

            itemKey = await reads.ItemKeyOfAsync(parsed, currentUser.Id, cancellationToken) ?? throw ApiException.NotFound(SessionNotFound);
        }

        var resolved = await items.ResolveAsync(itemKey!, ProjectRole.Member, field: sessionId is null ? "item" : "session", cancellationToken: cancellationToken);

        var take = TakeOf(limit);

        var read = await details.ReadAsync(resolved.Id, resolved.Key, sessionId, before, take, cancellationToken)
            ?? throw ApiException.NotFound(sessionId is null ? $"{resolved.Key} has no agent sessions." : SessionNotFound);

        var projectKey = PlanningReply.ProjectKeyOf(resolved.Key);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        var automations = await stateLocks.ForSessionsAsync([read.Session.Id], cancellationToken);
        return Reply(read, automations.GetValueOrDefault(read.Session.Id), resolved.Role, projectKey, McpOpenUrls.WorkItem(issuer, projectKey, resolved.Key), read.ItemKey!);
    }

    // A ritual's session: its project's members read it, and anyone else gets the not-found an unknown id gets. Its address is the run's.
    private async Task<CallToolResult> ReadRitualSessionAsync(RitualSessionRef ritual, Guid session, string? before, int? limit, CancellationToken cancellationToken)
    {
        ProjectRole role;
        try
        {
            role = await access.RequireAsync(ritual.ProjectId, ProjectRole.Member, cancellationToken);
        }
        catch (ApiException e) when (e.Code == ApiErrorCodes.NotFound)
        {
            throw ApiException.NotFound(SessionNotFound);
        }

        var take = TakeOf(limit);
        var read = await details.ReadRitualSessionAsync(session, ritual.Ritual, before, take, cancellationToken) ?? throw ApiException.NotFound(SessionNotFound);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        // No automation starts a ritual's session, so there is nothing to read for it.
        return Reply(read, null, role, ritual.ProjectKey, McpOpenUrls.RitualRun(issuer, ritual.ProjectKey, ritual.RitualId, ritual.RunId), $"ritual {ritual.Ritual}");
    }

    private static int TakeOf(int? limit)
    {
        var take = limit ?? DefaultLimit;
        return take is < 1 or > MaxLimit ? throw ApiException.Validation($"limit must be between 1 and {MaxLimit}.", "limit") : take;
    }

    private static CallToolResult Reply(AgentSessionDetail read, AutomationSessionView? automation, ProjectRole role, string projectKey, string openUrl, string subject)
    {
        var row = read.Session;
        // A live session has no end and no delivery attempts for anyone, as in the panel and the demo band.
        var end = IsLive(row.State)
            ? new AgentSessionEndView(null, null, null, null, ShowDeliveries: false)
            : AgentSessionVisibility.Apply(row.EndReason, row.EndDetail, read.RunLog, role);
        var result = new GetAgentSessionResult(
            projectKey,
            openUrl,
            new GetAgentSessionResult.SessionView(
                row.Id, read.ItemKey, read.Ritual, row.Connection, row.State, row.Started.ToString("O"),
                row.State == "stale" ? null : row.Ended?.ToString("O"),
                end.EndReason, end.EndText, end.EndDetail,
                end.RunLog is { } log ? new GetAgentSessionResult.RunLogView(log.Name, log.SizeBytes) : null,
                automation?.StateLocked == true, WorkItemResult.AutomationResultLine.From(automation?.Result)),
            [.. read.Activities.Select(a => new GetAgentSessionResult.ActivityView(a.Id, a.Type, a.Body, a.Action, a.Parameter, a.Result, a.Truncated, a.At.ToString("O")))],
            read.NextBefore,
            end.ShowDeliveries
                ? [.. read.Deliveries.Select(d => new GetAgentSessionResult.DeliveryView(d.Action, d.Attempt, d.At.ToString("O"), d.HttpStatus, d.Error, d.DurationMs, d.NextAttemptAt?.ToString("O")))]
                : []);
        return OrientReply.Of(result, $"{subject} agent session {row.Id}: {row.State}{(end.EndText is null ? string.Empty : $". {end.EndText}")}");
    }
}
