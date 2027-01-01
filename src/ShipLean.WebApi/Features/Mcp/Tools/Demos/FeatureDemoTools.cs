using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Sprint;
using ShipLean.WebApi.Features.Mcp.Transport;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Demos;

// The demo of a finished Feature, for agents: the filming instructions for one, and which Features still need one. Neither tool starts an agent run.
[McpServerToolType]
internal sealed class FeatureDemoTools(
    ProjectResolver projects, ItemResolver items, IWorkItemStore workItems, IFeatureDemoRuns runs, IFeatureDemoStates states, ICurrentAgent agent, CaptureSupport support)
{
    private const int DefaultLimit = 25;
    private const int MaxLimit = 50;

    [McpServerTool(Name = "create_feature_demo"), McpScope(McpScopes.Write)]
    [Description("Make a narrated demo video of a finished Feature yourself. Returns the instructions to follow as Markdown (read them all and do what they say), and a one-use upload link with the curl command that sends the finished video, its chapters, its script and its thumbnail (leave that part out when there is none). The instructions can be very long, and end with files to open with prompt_file. First, the Feature must be in a completed state, its project must have sprints off, and a retro analysis of the Feature must be saved since it was finished. Without the analysis this fails with a conflict: run it with planning_guide, part retro_analysis, with this Feature as the scope, save it, then call this again. If someone already asked for this demo and it waits for the analysis, saving the analysis starts it by itself: your next call then answers that an agent session is already making this demo, and you stop there. This starts no agent run: the Create demo button on the Feature does that, through the project's agent integration. Fails when the demo already has a live session. The upload link is valid for 24 hours and works once: never write it in a comment, slide or script. A new call revokes the old link, even when another agent is filming with it. list_feature_demos shows which finished Features have no demo.")]
    public async Task<CallToolResult> CreateFeatureDemo(
        [Description("The key of the finished Feature, such as SHIP-12.")] string feature,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(feature, ProjectRole.Member, field: "feature", cancellationToken: cancellationToken);
        var snapshot = await workItems.GetAsync(resolved.Id, cancellationToken);
        RequireFeature(resolved, snapshot.Type);

        var baseUrl = await support.BaseUrlAsync(cancellationToken);
        if (RequestOrigin.HostIsClusterService(baseUrl))
        {
            throw ApiException.Validation(
                "There is no upload URL: the only host available is a cluster service name, which a laptop cannot open. Ask an admin to set base_url to the public origin.");
        }

        var handover = await runs.CreateForAgentAsync(resolved.Id, baseUrl, AgentStamp.Of(agent) ?? "Agent", support.AgentAuthorizationId(), cancellationToken);
        var project = await support.ProjectOfAsync(resolved, cancellationToken);
        var brand = handover.Brand;

        // The hand-over's item key and URL are the hidden demo item's: they are left out.
        var result = new CreateFeatureDemoResult(
            project.Key, handover.PageUrl, handover.FeatureKey, snapshot.Title, handover.UploadUrl, handover.UploadExpiresAt, handover.MaxVideoBytes,
            $"curl --fail-with-body -F chapters=@chapters.json -F script=@script.md -F thumbnail=@thumbnail.png -F video=@demo.mp4 '{handover.UploadUrl}'",
            new CreateSprintDemoBrand(brand.LogoIsDefault, brand.LogoUrl, brand.LogoContentType, brand.LogoUrlExpiresAt, brand.TokensAreDefault, brand.LogoFallbackReason));
        var expires = handover.UploadExpiresAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        return McpToolResult.Of(
            JsonSerializer.SerializeToElement(result), $"{handover.FeatureKey}: the demo instructions follow. Upload before {expires}; the link works once.", handover.Instructions);
    }

    [McpServerTool(Name = "list_feature_demos"), McpScope(McpScopes.Read)]
    [Description("List a project's finished Features, newest first, to find those that still need a demo video. Each has its key, title, finished time (UTC), demo status, waits_for_analysis, video length and a link to its demo page. The demo status is one of these. none: there is no video, and no demo is on its way. requested: a demo is asked for and the upload link is out, but no new video has come back. It stays requested while an agent films after create_feature_demo. working: an agent session is making it. blocked: it waits for the Feature's retro analysis (waits_for_analysis is true), or it could not start (waits_for_analysis is false). failed: the upload link expired, or the agent session ended, and no new video came back. ready: it has a video. waits_for_analysis can be true here too: a newer demo waits for the analysis, and the older video is still shown. A video length means there is a video, whatever the status. What to do: leave requested and working alone. For blocked or failed, call create_feature_demo with the Feature's key. If it refuses because there is no retro analysis, run one (planning_guide, part retro_analysis, with the Feature as the scope), save it, and call create_feature_demo again. If the demo was waiting, saving the analysis starts it by itself, and that second call answers that an agent session is already making this demo: stop there. total counts every match, also those past the limit. create_feature_demo needs sprints off, while this list works either way.")]
    public async Task<CallToolResult> ListFeatureDemos(
        [Description("The project key, such as SHIP. Left out, your most recent project.")] string? project = null,
        [Description("true to list only the Features that have no demo video, including those where one is requested or being made. Default false.")] bool without_demo = false,
        [Description("How many Features to return: default 25, at most 50.")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        var found = await states.FinishedAsync(resolved.Id, without_demo, Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit), cancellationToken);
        var baseUrl = await support.BaseUrlAsync(cancellationToken);

        var result = new ListFeatureDemosResult(
            resolved.Key,
            McpOpenUrls.Backlog(baseUrl, resolved.Key, "features"),
            found.Total,
            [.. found.Rows.Select(row => new FeatureDemoLine(
                row.Key,
                row.Title,
                row.FinishedAt.ToUniversalTime(),
                JsonNamingPolicy.CamelCase.ConvertName(row.Status.ToString()),
                row.WaitsForAnalysis,
                row.DurationLabel,
                McpOpenUrls.FeatureDemo(baseUrl, resolved.Key, row.Key)))]);
        var which = without_demo ? "finished Features with no demo video" : "finished Features";
        return McpToolResult.Of(JsonSerializer.SerializeToElement(result), $"{resolved.Key}: {result.Features.Count} of {result.Total} {which}.");
    }

    // A hidden item's key is never repeated, not even back to the caller who sent it.
    private static void RequireFeature(ResolvedItem item, WorkItemTypeId type)
    {
        if (type == WorkItemTypeId.Feature)
        {
            return;
        }

        var named = WorkItemTypeRules.IsHidden(type) ? "That item" : item.Key;
        var article = type is WorkItemTypeId.Epic or WorkItemTypeId.Action ? "an" : "a";
        throw ApiException.Validation($"{named} is {article} {WorkItemTypeRules.Name(type)}, not a Feature. Give the key of a Feature.", "feature");
    }
}
