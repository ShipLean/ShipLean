using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Runs;

// K6's button and K10's hand-over. Every decision about who gets the upload link is IDemoRunStarter's; this checks what the caller may do first.
public sealed class SprintDemoRuns(
    NpgsqlDataSource dataSource,
    IDemoRunStarter starter,
    IAgentSessionStarter sessions,
    ISprintDemoReader reader,
    ICurrentUser currentUser,
    ISprintDemoGate gate,
    IProjectEvents events,
    IUsageEvents usage,
    TimeProvider time) : ISprintDemoRuns
{
    private const string RunAnalysisFirst =
        "This sprint has no retro analysis saved since it was closed, so its demo cannot be made yet. Run the analysis first: call planning_guide with part retro_analysis, "
        + "with this sprint as the scope, and save it. Then call create_sprint_demo again.";

    // Closed sprints only. A refusal (not closed, no agent, a live session) happens before anything changes, so a refused retry leaves the current link alive.
    public async Task<SprintDemoDto> CreateFromButtonAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await ReadSprintAsync(sprintId, cancellationToken);
        if (sprint.RolloverStatus != "decided")
        {
            throw ApiException.Validation("Close the sprint to make its demo.");
        }

        if (await sessions.PlanProjectAsync(sprint.ProjectId, null, cancellationToken) is { } projectBlock)
        {
            throw Refusal(projectBlock);
        }

        if (sprint.DemoWorkItemId is { } existing && (await sessions.PlanAsync(existing, null, null, cancellationToken)).Block is { } itemBlock)
        {
            throw Refusal(itemBlock);
        }

        // The upload link comes from the instance's base_url only (SHIP-1919): the request's Host is the caller's to choose. Checked before the item is made, so a refusal changes nothing.
        var baseUrl = await BaseUrlAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw ApiException.Validation(SprintDemoAutomaticRun.BaseUrlMessage);
        }

        if (!await gate.IsReadyAsync(sprintId, cancellationToken))
        {
            await SprintDemoGate.HoldAsync(dataSource, gate, events, usage, time, new SprintDemoGate.Held(sprint.ProjectId, sprintId, currentUser.Id), cancellationToken);
            return await reader.GetAsync(sprintId, cancellationToken);
        }

        var itemId = await starter.GetOrCreateItemAsync(sprint.ProjectId, sprintId, sprint.Name, cancellationToken);
        var request = new DemoRunRequest(sprint.ProjectId, sprintId, itemId, currentUser.Id, "button", baseUrl.TrimEnd('/'), "ShipLean", null);
        var outcome = await starter.StartSessionAsync(request, cancellationToken);
        if (outcome.Block is { } block)
        {
            throw Refusal(block);
        }

        return await reader.GetAsync(sprintId, cancellationToken);
    }

    // No agent check and no closed check. It refuses a sprint with no retro analysis, because the caller would make the video now, and
    // HandOverAsync refuses a live session on the item.
    public async Task<SprintDemoHandover> CreateForAgentAsync(Guid sprintId, string baseUrl, string agentStamp, Guid? authorizationId, CancellationToken cancellationToken = default)
    {
        var sprint = await ReadSprintAsync(sprintId, cancellationToken);
        if (!await gate.IsReadyAsync(sprintId, cancellationToken))
        {
            throw ApiException.Conflict(RunAnalysisFirst);
        }

        var itemId = await starter.GetOrCreateItemAsync(sprint.ProjectId, sprintId, sprint.Name, cancellationToken);
        var request = new DemoRunRequest(sprint.ProjectId, sprintId, itemId, currentUser.Id, "mcp", baseUrl, agentStamp, authorizationId);
        return await starter.HandOverAsync(request, cancellationToken);
    }

    private static ApiException Refusal(AgentStartBlock block) => block == AgentStartBlock.LiveSession
        ? ApiException.Conflict("An agent session is already making this demo.")
        : ApiException.Validation(AgentStartMessages.For(block));

    private async Task<string?> BaseUrlAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition("SELECT base_url FROM instance_settings", cancellationToken: cancellationToken));
    }

    private async Task<SprintFacts> ReadSprintAsync(Guid sprintId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<SprintFacts>(new CommandDefinition(
            "SELECT project_id AS projectId, name, rollover_status AS rolloverStatus, demo_work_item_id AS demoWorkItemId FROM sprint WHERE id = @sprintId AND archived_at IS NULL",
            new { sprintId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("That sprint was not found.");
    }

    private sealed record SprintFacts(Guid ProjectId, string Name, string? RolloverStatus, Guid? DemoWorkItemId);
}
