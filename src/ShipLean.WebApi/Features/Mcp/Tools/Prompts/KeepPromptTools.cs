using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// Declines a waiting built-in update and keeps the project's own text: the page's Keep mine as it is. Admin.
[McpServerToolType]
internal sealed class KeepPromptTools(ProjectResolver projects, IProjectAccess access, CaptureSupport support,
    IPromptWrites writes, IBuiltInPrompts builtIns, ICurrentUser currentUser, IUsageEvents events, IUsageScope scope, TimeProvider time)
{
    [McpServerTool(Name = "keep_prompt"), McpScope(McpScopes.Write)]
    [Description("Keep the project's own version of a prompt when a newer ShipLean built-in is waiting (prompts returns it as `update`): the built-in's change is turned down and the prompt is no longer flagged until the built-in changes again. Nothing else changes. Read the change with prompts first and pass its `update.built_in`; if a newer built-in has shipped since, the call is refused. Only a project admin can do this, and only when the person you work for asks.")]
    public async Task<CallToolResult> KeepPrompt(
        [Description("A prompt's key, such as guide or work.")] string prompt,
        [Description("The built-in whose change you turn down: `update.built_in` from prompts, such as built-in@1a2b3c4d.")] string built_in,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        CancellationToken cancellationToken = default)
    {
        var started = time.GetTimestamp();
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Admin, cancellationToken);
        var key = PromptArgs.Key(prompt);
        var wire = PromptKeys.ToWire(key);
        PromptArgs.CurrentBuiltIn(built_in, builtIns.Hash(key), "built_in");
        var saved = await writes.KeepMineAsync(resolved.Id, key, built_in, cancellationToken);
        SelfEmittedUsage.TrackOk(
            events, scope, time, started, UsageEventNames.PromptUpdateKept, currentUser.Id, "tool:keep_prompt", resolved.Id,
            new Dictionary<string, object> { [UsageProps.Prompt] = wire }, UsageSurface.Mcp);
        var result = new UsePromptVersionResult(
            resolved.Key, McpOpenUrls.Prompts(await support.BaseUrlAsync(cancellationToken), resolved.Key, wire), wire,
            PromptArgs.Wire(saved.Status), saved.InUseVersion);
        return PlanningReply.Of(
            result, $"Kept {wire} {PromptArgs.Label(saved.InUseVersion)}. It is not flagged again until the built-in changes.");
    }
}
