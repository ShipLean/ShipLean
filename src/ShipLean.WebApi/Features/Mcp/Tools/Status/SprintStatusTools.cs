using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Status;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Tools.Status;

[McpServerToolType]
internal sealed class SprintStatusTools(
    ProjectResolver projects,
    SprintResolver sprints,
    SprintStatusReads reads,
    ISprintMetrics metrics,
    ISprintStore sprintStore,
    IAgentAddresses addresses,
    ISprintDemoStates demoStates,
    ITokenEstimates estimates,
    ISprintsGate gate,
    TimeProvider clock)
{
    [McpServerTool(Name = "sprint_status"), McpScope(McpScopes.Read)]
    [Description("The stand-up picture for a sprint: goal, dates, days left, points committed, completed and remaining against the team's capacity (its velocity, working days and each member's days), the burndown trend, every item by state with who has it, the blocked items (tagged Blocked or waiting on an open blocked-by link), tasks with no story, and the sprint's demo status (none, closable, requested, working, ready, failed or blocked; ready means it has its video). A token project has no points, capacity, velocity, burndown or trend; it reports the sprint's token total and what is left, and each item's estimate. Use it for 'how is the sprint going?'. Refused with sprints_disabled when the project has sprints off.")]
    public async Task<CallToolResult> SprintStatus(
        [Description("The project key, such as SHIP. Leave out for the most recent project.")] string? project = null,
        [Description("current, next, or a sprint name. Defaults to current.")] string sprint = "current",
        CancellationToken cancellationToken = default)
    {
        var resolvedProject = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        await gate.RequireEnabledAsync(resolvedProject.Id, cancellationToken);
        var resolvedSprint = await sprints.ResolveAsync(resolvedProject.Id, sprint, cancellationToken: cancellationToken);
        var head = await reads.HeadAsync(resolvedSprint.Id, cancellationToken);
        var items = await reads.ItemsAsync(resolvedSprint.Id, cancellationToken);
        var sprintMetrics = await metrics.GetSprintAsync(resolvedSprint.Id, cancellationToken);
        var capacity = await sprintStore.GetCapacityAsync(resolvedSprint.Id, cancellationToken);
        var demoStatus = await demoStates.StatusAsync(resolvedSprint.Id, cancellationToken);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;

        var today = SprintLabels.Today(clock);
        var running = SprintLabels.Phase(head.StartDate, head.EndDate, today) == SprintPhase.Current;
        var total = McpTokenTotal.From(sprintMetrics.Tokens);
        var shown = total is null ? null : await estimates.ForAsync(resolvedProject.Id, [.. items.Select(item => item.Id)], cancellationToken);
        var rows = items.Select(item => new SprintStatusResult.StatusItem(
            item.Key, item.Title, item.Type, item.State, item.Assignee, total is null ? item.Points : null, item.BlockedBy, McpEstimate.From(shown?[item.Id]))).ToList();
        var blocked = items.Zip(rows).Where(pair => pair.First.Blocked).Select(pair => pair.Second).ToList();
        var unparented = items.Zip(rows).Where(pair => pair.First.Unparented && pair.First.Type == "task").Select(pair => pair.Second).ToList();
        var states = items.Zip(rows)
            .GroupBy(pair => (pair.First.State, pair.First.StateCategory))
            .Select(group => new SprintStatusResult.StateGroup(group.Key.State, group.Key.StateCategory, [.. group.Select(pair => pair.Second)]))
            .ToList();
        var burndown = sprintMetrics.Burndown.Select(point => new SprintStatusResult.BurndownEntry(point.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), point.Remaining, point.Ideal)).ToList();
        var last = sprintMetrics.Burndown.Count > 0 ? sprintMetrics.Burndown[^1] : null;
        var trend = last is null ? null : Trend(last);
        var timeLabel = SprintLabels.Time(head.StartDate, head.EndDate, today);

        var result = new SprintStatusResult(
            resolvedProject.Key, McpOpenUrls.Taskboard(issuer, resolvedProject.Key, resolvedSprint.Id),
            head.Name, head.Goal, head.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), head.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            running ? head.EndDate.DayNumber - today.DayNumber : null, timeLabel,
            total is null ? sprintMetrics.Committed : null, total is null ? sprintMetrics.Completed : null, total is null ? sprintMetrics.Remaining : null,
            capacity.Members.Count > 0 ? capacity.TeamTotal : null, total is null ? capacity.Velocity : null, capacity.WorkingDays,
            [.. capacity.Members.Select(m => new SprintStatusResult.CapacityMember(m.User.Name, capacity.Velocity is null ? null : m.Days ?? capacity.DefaultDays, m.Points))], trend, burndown, states, blocked, unparented,
            JsonNamingPolicy.CamelCase.ConvertName(demoStatus.ToString()), total, total is null ? null : TokenWords.NoCapacity);
        var progress = total is null ? $"{sprintMetrics.Completed} of {sprintMetrics.Committed} points done" : total.Describe("tokens in the sprint");
        return StatusReply.Of(result, $"{head.Name} ({resolvedProject.Key}): {timeLabel}. {progress}, {blocked.Count} blocked.");
    }

    private static string Trend(BurndownPoint last)
    {
        if (last.Remaining > last.Ideal)
        {
            return "behind";
        }
        return last.Remaining < last.Ideal ? "ahead" : "on_track";
    }
}
