using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.Videos;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Features.Mcp.Tools.Settings;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// Changes who can watch a video ShipLean published from a work item. Making a video public can't really be taken back, so it previews first. Admin.
[McpServerToolType]
internal sealed class SetVideoVisibilityTool(
    ItemResolver items,
    CaptureSupport support,
    PlanEnvelope envelope,
    IYouTubeConnections connections,
    IPublishedVideos videos,
    IPublishedVideoVisibility visibilities,
    ICurrentUser currentUser,
    IUsageEvents events,
    IUsageScope scope,
    TimeProvider time)
{
    private const string PlanKind = "set_video_visibility";
    private const string Source = "tool:set_video_visibility";

    [McpServerTool(Name = "set_video_visibility"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Change who can watch a video on YouTube: public, unlisted or private. Only when the person you work for asks. It reaches only videos ShipLean published from the named work item: publish_video videos, sprint demos and Feature demos (by the demo's own item), a demo video that a remade demo replaced included. Only a project admin can run it. Without `plan` it only previews and changes nothing. Call again with the same arguments and the `plan` it returned to change it. Making a video private is the step that can be undone: do that before delete_video, which can't be undone. If the video is scheduled in YouTube Studio, changing its visibility removes the schedule.")]
    public async Task<CallToolResult> SetVideoVisibility(
        [Description("The key of the item the video was published from, such as SHIP-12. For a sprint demo or a Feature demo, the demo's own item.")] string key,
        [Description("public, unlisted or private.")] string visibility,
        [Description("Which video, when the item has more than one: its YouTube link or id, or its file name.")] string? video = null,
        [Description("The plan a preview returned. Pass it with the same arguments to change the visibility.")] string? plan = null,
        CancellationToken cancellationToken = default)
    {
        var started = time.GetTimestamp();
        var item = await items.ResolveAsync(key, ProjectRole.Admin, field: "key", cancellationToken: cancellationToken);
        var channel = await connections.ReadAsync(item.ProjectId, cancellationToken);
        if (channel.Status == YouTubeConnectionStatus.Off)
        {
            throw ApiException.NotFound("YouTube is not set up on this instance.");
        }

        if (channel.Status != YouTubeConnectionStatus.Connected)
        {
            throw ApiException.Conflict(
                "The project has no connected YouTube channel. A project admin connects one in the browser (Project settings, Demos, Connect YouTube) and runs its check.");
        }

        var asked = SettingsWire.Parse<YouTubeVisibility>(visibility, "visibility");
        var picked = await videos.PickAsync(item.Id, video, cancellationToken);
        var project = await support.ProjectOfAsync(item, cancellationToken);
        var openUrl = McpOpenUrls.WorkItem(await support.BaseUrlAsync(cancellationToken), project.Key, item.Key);
        var before = SettingsWire.Of(picked.Privacy);
        var wanted = SettingsWire.Of(asked);
        var sealedPlan = new SetVideoVisibilityPlan(item.Id, picked.RowId, picked.YouTubeVideoId, wanted);

        if (plan is null)
        {
            return PlanningReply.Of(
                new SetVideoVisibilityResult(
                    project.Key, openUrl, false, item.Key, picked.Title, picked.Url, picked.FileName, before, wanted,
                    envelope.Seal(PlanKind, item.ProjectId, sealedPlan), (int)PlanEnvelope.Lifetime.TotalMinutes),
                $"Preview: would change who can watch \"{picked.Title}\" ({picked.Url}). ShipLean has it on record as {before}; it would be {wanted}. {Meaning(asked, picked)} Nothing was changed; call set_video_visibility again with the same arguments and the `plan` value from the JSON below to change it.");
        }

        if (envelope.Open<SetVideoVisibilityPlan>(PlanKind, plan, item.ProjectId) != sealedPlan)
        {
            throw ApiException.Validation("The item, the video or the visibility changed since the preview. Nothing was changed. Preview again.", "plan");
        }

        var given = await ApplyAsync(picked, asked, started, cancellationToken);
        var now = SettingsWire.Of(given);
        return PlanningReply.Of(
            new SetVideoVisibilityResult(project.Key, openUrl, true, item.Key, picked.Title, picked.Url, picked.FileName, before, now, null, null),
            given == asked
                ? $"\"{picked.Title}\" is now {now} on YouTube: {picked.Url}"
                : $"YouTube gave \"{picked.Title}\" the visibility {now}, not the {wanted} you asked for, and ShipLean recorded {now}. The channel or its account settings decide this: {picked.Url}");
    }

    private static string Meaning(YouTubeVisibility visibility, PublishedVideo video)
    {
        if (visibility == YouTubeVisibility.Public)
        {
            return "Public: anyone can find and watch it.";
        }

        if (visibility == YouTubeVisibility.Unlisted)
        {
            return "Unlisted: anyone with the link can watch it.";
        }

        const string Private = "Private: only the channel's owner can watch it. If the video is scheduled in YouTube Studio, the schedule is removed.";
        if (video.Source is not (PublishedVideoSource.SprintDemo or PublishedVideoSource.FeatureDemo))
        {
            return Private;
        }

        var shownOn = video.Source == PublishedVideoSource.SprintDemo ? "Demo tab" : "Demo page";
        return video.FileKept
            ? $"{Private} A private demo no longer plays from YouTube on the {shownOn}: the file ShipLean kept plays instead."
            : $"{Private} A private demo no longer plays from YouTube on the {shownOn}.";
    }

    // One youtube_visibility_changed per applied call that set out to reach YouTube, ok or error.
    private async Task<YouTubeVisibility> ApplyAsync(PublishedVideo video, YouTubeVisibility visibility, long started, CancellationToken cancellationToken)
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [UsageProps.VideoKind] = VideoKinds.Of(video.Source),
        };
        YouTubeVisibility given;
        try
        {
            given = await visibilities.SetAsync(video, visibility, cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            events.Track(new UsageEvent(
                UsageEventNames.ItemVideoYouTubeVisibilityChanged, UsageSurface.Mcp, UsageActor.ForUser(currentUser.Id), video.ProjectId, 1, UsageOutcome.Error,
                failure is ApiException api ? api.Code : ApiErrorCodes.Internal, (long)time.GetElapsedTime(started).TotalMilliseconds, Source,
                time.GetUtcNow(), properties));
            throw;
        }

        SelfEmittedUsage.TrackOk(
            events, scope, time, started, UsageEventNames.ItemVideoYouTubeVisibilityChanged, currentUser.Id, Source, video.ProjectId, properties, UsageSurface.Mcp);
        return given;
    }
}
