using System.Data.Common;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Application.Features.AgentDispatch.RunLogs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;

namespace ShipLean.Application.Features.AgentDispatch;

// Opens an agent session: one transaction inserts the session (submitted) and its `created` delivery, rendered by
// AgentContextRenderer. The partial unique index ux_agent_session_live decides a race, so a second starter finds the item
// taken and writes nothing. Nothing is sent here: the delivery service sends the outbox. An archived connection counts as no connection.
// The blob store is lazy: this starter is built at startup (AgentDispatchSubscriber), and making a folder store then
// would stop the host when its folder is not writable, before any attachment is read.
// One live session per item (ux_agent_session_live), plus one per design (ux_agent_session_live_design).
// Every implement session gets its one-use agent-log upload link (C10) on the winning transaction, and the `created` guidance names it.
public sealed class AgentSessionStarter(
    NpgsqlDataSource dataSource, IProjectAgentSettings projectSettings, IAgentConnections connections, IAgentStartLimits limits, AgentSessionNotifier notifier, TimeProvider time, Lazy<IBlobStore> blobs,
    AgentRunLogLinks runLogLinks, ILogger<AgentSessionStarter> logger) : IAgentSessionStarter
{
    // agent-relay refuses a body over 1 MiB (413, then retries until the session fails), so the body is kept under this.
    private const int MaxBodyBytes = 900_000;

    private readonly AgentContextLoader _loader = new(dataSource, blobs, logger);

    // The agent check at project level: null when an agent can start for the project, else why not. connectionId, when given,
    // wins over the project's connection, so an override works on a project with none.
    public Task<AgentStartBlock?> PlanProjectAsync(Guid projectId, Guid? connectionId, CancellationToken cancellationToken)
        => PlanProjectAsync(projectId, connectionId, countsTowardLimits: true, cancellationToken);

    // A design session does not count towards a connection's limit on live sessions (IAgentStartLimits), so StartDesignAsync asks without it.
    private async Task<AgentStartBlock?> PlanProjectAsync(Guid projectId, Guid? connectionId, bool countsTowardLimits, CancellationToken cancellationToken)
    {
        var settings = await projectSettings.GetAsync(projectId, cancellationToken);
        var agent = (connectionId ?? settings.ConnectionId) is { } id ? await connections.GetAsync(id, cancellationToken) : null;
        if (agent is null || agent.ArchivedAt is not null)
        {
            return AgentStartBlock.NoConnection;
        }

        if (string.IsNullOrWhiteSpace(settings.RepoUrl))
        {
            return AgentStartBlock.NoRepository;
        }

        return countsTowardLimits ? await limits.CheckAsync(projectId, agent, cancellationToken) : null;
    }

    public async Task<AgentStartPlan> PlanAsync(Guid workItemId, Guid? connectionId, string? prompt, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That work item was not found.");
        // connectionId overrides the project's connection for every check below; a blank prompt is no prompt.
        prompt = string.IsNullOrWhiteSpace(prompt) ? null : prompt;
        var block = await PlanProjectAsync(projectId, connectionId, countsTowardLimits: true, cancellationToken);
        var settings = await projectSettings.GetAsync(projectId, cancellationToken);
        if (block is AgentStartBlock.NoConnection)
        {
            return new AgentStartPlan(AgentStartBlock.NoConnection, Guid.Empty, string.Empty, string.Empty);
        }

        var agentId = (connectionId ?? settings.ConnectionId)!.Value;
        if (block is AgentStartBlock.NoRepository)
        {
            return new AgentStartPlan(AgentStartBlock.NoRepository, agentId, string.Empty, string.Empty);
        }

        var repoUrl = settings.RepoUrl!; // PlanProjectAsync found neither NoConnection nor NoRepository, so the repository is set
        var live = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            $"SELECT EXISTS (SELECT 1 FROM agent_session WHERE work_item_id = @workItemId AND mode <> 'design' AND state IN {AgentSessionStates.LiveSql})",
            new { workItemId }, cancellationToken: cancellationToken));
        // A live session on the item is the more useful answer than the connection's limit.
        return new AgentStartPlan(live ? AgentStartBlock.LiveSession : block, agentId, repoUrl, settings.BaseBranch, prompt);
    }

    // connectionId and prompt: see PlanAsync;
    // the prompt goes to the agent as guidance and the session stores the connection it ran with.
    // transition is the move that fired an automation, carried in the context; null for a person's Start agent.
    // mode is stored on the session (implement unless said otherwise); a propose session needs the item's github_issue (Validation
    // otherwise, before anything is written) and gets the allowlisted context (IAgentSessionStarter.StartWinnerAsync).
    public async Task<AgentStartOutcome> StartAsync(
        Guid workItemId, Guid creatorId, Guid? connectionId, string? prompt, AgentTransitionInput? transition, CancellationToken cancellationToken,
        AgentSessionMode mode = AgentSessionMode.Implement)
    {
        var plan = await PlanAsync(workItemId, connectionId, prompt, cancellationToken);
        if (plan.Block is { } block)
        {
            return new AgentStartOutcome(null, block);
        }

        var sessionId = Guid.CreateVersion7();
        var now = time.GetUtcNow();
        var input = await LoadAsync(workItemId, sessionId, now, plan, creatorId, plan.Prompt, mode, null, cancellationToken) with { Transition = transition };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await InsertSessionAsync(connection, transaction, sessionId, workItemId, plan, now, creatorId, mode, cancellationToken))
        {
            return new AgentStartOutcome(null, AgentStartBlock.LiveSession);
        }

        var runLogUrl = await IssueRunLogLinkAsync(transaction, workItemId, sessionId, creatorId, plan.ConnectionId, mode, cancellationToken);
        var body = RenderBody(input with { RunLogUrl = runLogUrl }, workItemId);
        await InsertDeliveryAsync(connection, transaction, sessionId, body, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(sessionId);
        return new AgentStartOutcome(sessionId, null);
    }

    // Opens a design's session (C5): mode design, design_name set, startText as the guidance. A live Feature session does not block it, and it never blocks
    // Start agent: ux_agent_session_live_design is the design's own slot. Block is LiveSession when the design already has a live session (a concurrent
    // starter won the race, nothing is written); the project's connection and repository checks are the Feature's. The session gets no run-log link.
    public async Task<AgentStartOutcome> StartDesignAsync(
        Guid workItemId, string designName, Guid creatorId, string startText, CancellationToken cancellationToken)
    {
        await using var read = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectId = await read.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That work item was not found.");
        var block = await PlanProjectAsync(projectId, null, countsTowardLimits: false, cancellationToken);
        var settings = await projectSettings.GetAsync(projectId, cancellationToken);
        if (block is { } refused)
        {
            return new AgentStartOutcome(null, refused);
        }

        var plan = new AgentStartPlan(null, settings.ConnectionId!.Value, settings.RepoUrl!, settings.BaseBranch, startText); // PlanProjectAsync found both set
        var sessionId = Guid.CreateVersion7();
        var now = time.GetUtcNow();
        var input = (await LoadAsync(workItemId, sessionId, now, plan, creatorId, startText, AgentSessionMode.Design, null, cancellationToken)).AsDesign();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var inserted = await connection.ExecuteAsync(new CommandDefinition(
            $"""
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode, design_name)
            VALUES (@sessionId, @workItemId, @connectionId, 'submitted', @repoUrl, @baseBranch, @now, @creatorId, @now, 'design', @designName)
            ON CONFLICT (work_item_id, design_name) WHERE state IN {AgentSessionStates.LiveSql} AND mode = 'design' AND stop_requested_at IS NULL DO NOTHING
            """,
            new { sessionId, workItemId, connectionId = plan.ConnectionId, repoUrl = plan.RepoUrl, baseBranch = plan.BaseBranch, now, creatorId, designName }, transaction, cancellationToken: cancellationToken));
        if (inserted == 0)
        {
            return new AgentStartOutcome(null, AgentStartBlock.LiveSession);
        }

        await InsertDeliveryAsync(connection, transaction, sessionId, RenderBody(input, workItemId), now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(sessionId);
        return new AgentStartOutcome(sessionId, null);
    }

    // Like StartAsync, but the caller's prompt is made only by the starter that wins the race, on the winning transaction, so a prompt that
    // issues a token or revokes one (a sprint demo's upload link) never does it for a loser. Order: plan (a block, a live session included, returns
    // with nothing done); load the context with no lock; lock the item row; insert the session, and if the live-session index refuses it roll back and
    // return LiveSession without calling winnerPrompt; call winnerPrompt on the transaction; render the body; insert the delivery; commit.
    // Anything thrown after the insert rolls back the session, the delivery and whatever winnerPrompt wrote.
    // fence, when given, runs on the winning transaction right after the insert (before winnerPrompt): false rolls everything back
    // and returns an outcome with neither a session nor a block.
    public Task<AgentStartOutcome> StartWinnerAsync(
        Guid workItemId, Guid creatorId, Guid? connectionId, Func<DbTransaction, CancellationToken, Task<string>> winnerPrompt, CancellationToken cancellationToken,
        AgentSessionMode mode = AgentSessionMode.Implement, IReadOnlyList<AgentRelatedWork>? relatedItems = null, Func<DbTransaction, CancellationToken, Task<bool>>? fence = null)
        => StartFencedAsync(
            workItemId, creatorId, connectionId, winnerPrompt, null, fence is null ? null : (transaction, _, token) => fence(transaction, token), mode, relatedItems,
            cancellationToken);

    // StartWinnerAsync for a board automation: the transition goes into the context, and the fence is told the session's id so the
    // run can take it on the winning transaction.
    public Task<AgentStartOutcome> StartAutomationAsync(
        Guid workItemId, Guid creatorId, Guid? connectionId, string guidance, AgentTransitionInput transition,
        Func<DbTransaction, Guid, CancellationToken, Task<bool>> fence, CancellationToken cancellationToken)
        => StartFencedAsync(
            workItemId, creatorId, connectionId, (_, _) => Task.FromResult(guidance), transition, fence, AgentSessionMode.Implement, null, cancellationToken);

    private async Task<AgentStartOutcome> StartFencedAsync(
        Guid workItemId, Guid creatorId, Guid? connectionId, Func<DbTransaction, CancellationToken, Task<string>> winnerPrompt, AgentTransitionInput? transition,
        Func<DbTransaction, Guid, CancellationToken, Task<bool>>? fence, AgentSessionMode mode, IReadOnlyList<AgentRelatedWork>? relatedItems,
        CancellationToken cancellationToken)
    {
        if (relatedItems?.Count > IAgentSessionStarter.MaxRelatedItems)
        {
            throw new ArgumentOutOfRangeException(nameof(relatedItems), $"A propose session takes at most {IAgentSessionStarter.MaxRelatedItems} related items.");
        }

        var plan = await PlanAsync(workItemId, connectionId, null, cancellationToken);
        if (plan.Block is { } block)
        {
            return new AgentStartOutcome(null, block);
        }

        var sessionId = Guid.CreateVersion7();
        var now = time.GetUtcNow();
        var input = await LoadAsync(workItemId, sessionId, now, plan, creatorId, null, mode, relatedItems, cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        if (!await InsertSessionAsync(connection, transaction, sessionId, workItemId, plan, now, creatorId, mode, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new AgentStartOutcome(null, AgentStartBlock.LiveSession);
        }

        if (fence is not null && !await fence(transaction, sessionId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new AgentStartOutcome(null, null);
        }

        var prompt = await winnerPrompt(transaction, cancellationToken);
        var runLogUrl = await IssueRunLogLinkAsync(transaction, workItemId, sessionId, creatorId, plan.ConnectionId, mode, cancellationToken);
        var body = RenderBody(input with { Guidance = prompt, Transition = transition, RunLogUrl = runLogUrl }, workItemId);
        await InsertDeliveryAsync(connection, transaction, sessionId, body, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(sessionId);
        return new AgentStartOutcome(sessionId, null);
    }

    // A propose session's input is the allowlisted one (it throws Validation when the item has no github_issue, so nothing is written); it
    // never sees plan.RepoUrl, only the base branch. Implement and demo load the implement input; a demo one carries its mode so the
    // renderer sends shipleanMode, and drops the item's comments and attachments (AgentContextInput.AsDemo).
    private async Task<AgentContextInput> LoadAsync(
        Guid workItemId, Guid sessionId, DateTimeOffset now, AgentStartPlan plan, Guid creatorId, string? prompt, AgentSessionMode mode,
        IReadOnlyList<AgentRelatedWork>? relatedItems, CancellationToken cancellationToken)
    {
        if (mode == AgentSessionMode.Propose)
        {
            return await _loader.LoadProposeAsync(workItemId, sessionId, now, plan.ConnectionId, creatorId, plan.BaseBranch, prompt, relatedItems ?? [], cancellationToken);
        }

        var input = await _loader.LoadAsync(
            workItemId, sessionId, now, plan.ConnectionId, creatorId, new AgentRepositoryInput(plan.RepoUrl, plan.BaseBranch), prompt, cancellationToken);
        return mode == AgentSessionMode.Demo ? input.AsDemo() : input with { Mode = mode };
    }

    // The attachment is stamped with the connection's name, as the agent that uploaded it for the session's creator. A propose session gets
    // no link: its envelope carries only the allowlisted input, and a link would let a read-only run write to the item. The request's origin
    // (fallbackBaseUrl) is deliberately not passed: the link comes from instance_settings.base_url only (AgentRunLogLinks.IssueAsync).
    private async Task<string?> IssueRunLogLinkAsync(
        DbTransaction transaction, Guid workItemId, Guid sessionId, Guid creatorId, Guid connectionId, AgentSessionMode mode, CancellationToken cancellationToken)
    {
        if (mode == AgentSessionMode.Propose)
        {
            return null;
        }

        var agent = await connections.GetAsync(connectionId, cancellationToken) ?? throw new InvalidOperationException("The session's agent connection disappeared while it started.");
        return await runLogLinks.IssueAsync(transaction, workItemId, sessionId, creatorId, agent.Name, cancellationToken);
    }

    // False when the partial unique index ux_agent_session_live finds the item taken.
    private static async Task<bool> InsertSessionAsync(
        NpgsqlConnection connection, DbTransaction transaction, Guid sessionId, Guid workItemId, AgentStartPlan plan, DateTimeOffset now, Guid creatorId, AgentSessionMode mode, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            $"""
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode)
            VALUES (@sessionId, @workItemId, @connectionId, 'submitted', @repoUrl, @baseBranch, @now, @creatorId, @now, @mode)
            ON CONFLICT (work_item_id) WHERE state IN {AgentSessionStates.LiveSql} AND mode <> 'design' DO NOTHING
            """,
            new { sessionId, workItemId, connectionId = plan.ConnectionId, repoUrl = plan.RepoUrl, baseBranch = plan.BaseBranch, now, creatorId, mode = AgentSessionModes.ToWire(mode) }, transaction, cancellationToken: cancellationToken)) > 0;

    public static Task InsertDeliveryAsync(DbConnection connection, DbTransaction transaction, Guid sessionId, string body, DateTimeOffset now, CancellationToken cancellationToken)
        => connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO agent_delivery (id, session_id, seq, action, body, next_attempt_at, status, created_at)
            VALUES (@id, @sessionId, 1, 'created', @body::jsonb, @now, 'pending', @now)
            """,
            new { id = Guid.CreateVersion7(), sessionId, body, now }, transaction, cancellationToken: cancellationToken));

    // The `created` body as JSON, kept under MaxBodyBytes: first with every attachment as a link only, then without the oldest comments
    // (as many as it takes; the context says how many were left out).
    private string RenderBody(AgentContextInput input, Guid workItemId)
    {
        var body = Serialize(input);
        if (Size(body) <= MaxBodyBytes)
        {
            return body;
        }

        input = input with { Item = input.RequiredItem with { Attachments = input.RequiredItem.Attachments?.Select(a => a with { Text = null }).ToList() } };
        body = Serialize(input);
        if (Size(body) <= MaxBodyBytes || input.Comments.Count == 0)
        {
            return Log(body, workItemId, 0);
        }

        var ordered = input.Comments.OrderBy(c => c.CreatedAt).ToList();
        AgentContextInput Without(int dropped) => input with
        {
            Comments = ordered.Skip(dropped).ToList(),
            Guidance = $"{input.Guidance}{(string.IsNullOrWhiteSpace(input.Guidance) ? string.Empty : "\n\n")}Note: the {dropped} oldest comment{(dropped == 1 ? " was" : "s were")} left out to keep this message under the size limit.",
        };
        int low = 1, high = ordered.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (Size(Serialize(Without(middle))) <= MaxBodyBytes)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return Log(Serialize(Without(low)), workItemId, low);
    }

    private string Log(string body, Guid workItemId, int droppedComments)
    {
        logger.LogWarning("The agent context of work item {WorkItemId} was over the size limit: attachments sent as links, {Dropped} comments left out, {Bytes} bytes", workItemId, droppedComments, Size(body));
        return body;
    }

    private static string Serialize(AgentContextInput input) => AgentContextRenderer.RenderCreated(input).ToJsonString();

    private static int Size(string body) => System.Text.Encoding.UTF8.GetByteCount(body);
}
