using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The settings page's Check and connect, which is also how a connected channel's visibility changes. It uploads a real video, so it previews first. Admin.
// A check YouTube refuses is a result, not an error: the channel is left pending with the reason.
[McpServerToolType]
internal sealed class CheckYouTubeChannelTool(
    ProjectResolver projects,
    IProjectAccess access,
    CaptureSupport support,
    PlanEnvelope envelope,
    IYouTubeConnections connections,
    ICurrentUser currentUser,
    IUsageEvents events,
    IUsageScope scope,
    TimeProvider time)
{
    private const string PlanKind = "check_youtube_channel";

    [McpServerTool(Name = "check_youtube_channel"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Check the YouTube channel a project's sprint demos go to, and connect it at a visibility. This is also how to change the visibility. The check uploads a real 2-second test video to the channel, reads its visibility back and deletes it, and it uses one of the 100 uploads a day the instance's Google project has for every channel. Without `plan` it only previews and uploads nothing. Call again with the same arguments and the `plan` it returned to run it. A failed check leaves the channel pending, even one that was connected. A person connects a channel first, on the settings page. Only a project admin can run it, and only when the person you work for asks.")]
    public async Task<CallToolResult> CheckYouTubeChannel(
        [Description("public, unlisted or private. Leave it out to check a connected channel at the visibility it has.")] string? visibility = null,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The plan a preview returned. Pass it with the same arguments to run the check.")] string? plan = null,
        CancellationToken cancellationToken = default)
    {
        var started = time.GetTimestamp();
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Admin, cancellationToken);
        var current = await connections.ReadAsync(resolved.Id, cancellationToken);
        if (current.Status == YouTubeConnectionStatus.Off)
        {
            throw ApiException.NotFound("YouTube is not set up on this instance.");
        }

        if (current.Status == YouTubeConnectionStatus.NotConnected)
        {
            throw ApiException.Conflict("There is no YouTube channel to check. A project admin connects one in the browser: Project settings, Demos, Connect YouTube.");
        }

        var chosen = string.IsNullOrWhiteSpace(visibility)
            ? current.Visibility ?? throw ApiException.Validation("Say which visibility to check: public, unlisted or private.", "visibility")
            : SettingsWire.Parse<YouTubeVisibility>(visibility, "visibility");
        var openUrl = McpOpenUrls.ProjectSettings(await support.BaseUrlAsync(cancellationToken), resolved.Key, "demos");
        var sealedPlan = new CheckYouTubePlan(current.ChannelTitle, SettingsWire.Of(current.Status), SettingsWire.Of(chosen));
        if (plan is null)
        {
            return PlanningReply.Of(
                new CheckYouTubeChannelResult(
                    resolved.Key, openUrl, false, current.ChannelTitle, sealedPlan.Visibility, null, sealedPlan.Status, current.CheckedLabel, current.Refusal,
                    envelope.Seal(PlanKind, resolved.Id, sealedPlan), (int)PlanEnvelope.Lifetime.TotalMinutes),
                $"Preview: would upload a real 2-second test video to {current.ChannelTitle} as {sealedPlan.Visibility}, read its visibility back and delete it. It uses one of the Google project's 100 uploads a day, shared by every channel on this instance. If the check fails the channel is left pending and demos stop going to YouTube until one passes. Nothing was uploaded; call check_youtube_channel again with the same arguments and the `plan` value from the JSON below to run it.");
        }

        if (envelope.Open<CheckYouTubePlan>(PlanKind, plan, resolved.Id) != sealedPlan)
        {
            throw ApiException.Validation("The visibility or the channel changed since the preview. Nothing was uploaded. Preview again.", "plan");
        }

        var after = await connections.CheckAsync(resolved.Id, chosen, cancellationToken);
        SelfEmittedUsage.TrackOk(events, scope, time, started, UsageEventNames.ProjectYouTubeChanged, currentUser.Id, "tool:check_youtube_channel", resolved.Id, surface: UsageSurface.Mcp);
        var passed = after.Status == YouTubeConnectionStatus.Connected;
        return PlanningReply.Of(
            new CheckYouTubeChannelResult(
                resolved.Key, openUrl, true, after.ChannelTitle, sealedPlan.Visibility, passed, SettingsWire.Of(after.Status), after.CheckedLabel, after.Refusal, null, null),
            passed
                ? $"{after.ChannelTitle} is connected at {sealedPlan.Visibility}. {after.Refusal}".TrimEnd()
                : $"The check failed and {after.ChannelTitle} is pending: {after.Refusal}");
    }
}
