using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.Videos;
using ShipLean.Core;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Features.Mcp.Tools.Settings;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// Deletes a video ShipLean put on YouTube from a work item. YouTube can't undo it, so it previews first. Admin.
[McpServerToolType]
internal sealed class DeleteVideoTool(
    ItemResolver items,
    CaptureSupport support,
    PlanEnvelope envelope,
    IYouTubeConnections connections,
    IPublishedVideos videos,
    IPublishedVideoDeletes deletes,
    ICurrentAgent agent,
    ICurrentUser currentUser,
    IUsageEvents events,
    IUsageScope scope,
    IViewerZone viewerZone,
    TimeProvider time)
{
    private const string PlanKind = "delete_video";

    [McpServerTool(Name = "delete_video"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Delete a video from the project's YouTube channel. YouTube can't undo it: the video's views, comments and link are lost. Only when the person you work for asks for this video to be deleted. It reaches only videos ShipLean published from this item: publish_video videos, a sprint demo or a Feature demo (name the demo's own item) and the older video of a remade demo. Without `plan` it only previews and deletes nothing. Call again with the same arguments and the `plan` it returned to delete the video. Only a project admin can run it. A file attached to the item is not touched.")]
    public async Task<CallToolResult> DeleteVideo(
        [Description("The item's key, such as SHIP-12.")] string key,
        [Description("Which video: its YouTube link or id, or its file name. Leave it out when the item has only one published video.")] string? video = null,
        [Description("The plan a preview returned. Pass it with the same arguments to delete the video.")] string? plan = null,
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

        var picked = await videos.PickAsync(item.Id, video, cancellationToken);
        var project = await support.ProjectOfAsync(item, cancellationToken);
        var openUrl = McpOpenUrls.WorkItem(await support.BaseUrlAsync(cancellationToken), project.Key, item.Key);
        var sealedPlan = new DeleteVideoPlan(item.Id, picked.RowId, picked.YouTubeVideoId);
        var preview = new DeleteVideoResult(
            project.Key, openUrl, false, item.Key, picked.Title, picked.Url, picked.FileName, picked.FileKept, SettingsWire.Of(picked.Privacy),
            picked.PublishedAt, null, null, null);

        if (plan is null)
        {
            return PlanningReply.Of(
                preview with { Plan = envelope.Seal(PlanKind, item.ProjectId, sealedPlan), ExpiresInMinutes = (int)PlanEnvelope.Lifetime.TotalMinutes },
                Preview(picked, viewerZone.Zone));
        }

        if (envelope.Open<DeleteVideoPlan>(PlanKind, plan, item.ProjectId) != sealedPlan)
        {
            throw ApiException.Validation("The item or the video changed since the preview. Nothing was deleted. Preview again.", "plan");
        }

        var gone = await DeleteAsync(picked, started, cancellationToken);
        var outcome = gone
            ? $"\"{picked.Title}\" was already deleted. ShipLean has it marked as deleted."
            : $"Deleted \"{picked.Title}\" from YouTube.";
        return PlanningReply.Of(preview with { Applied = true, WasAlreadyGone = gone }, outcome);
    }

    // The delete and its one usage event, ok or error.
    private async Task<bool> DeleteAsync(PublishedVideo video, long started, CancellationToken cancellationToken)
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [UsageProps.VideoKind] = VideoKinds.Of(video.Source),
        };
        const string source = "tool:delete_video";
        bool gone;
        try
        {
            gone = await deletes.DeleteAsync(video, AgentStamp.Of(agent), cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            events.Track(new UsageEvent(
                UsageEventNames.ItemVideoYouTubeDeleted, UsageSurface.Mcp, UsageActor.ForUser(currentUser.Id), video.ProjectId, 1, UsageOutcome.Error,
                failure is ApiException api ? api.Code : ApiErrorCodes.Internal, (long)time.GetElapsedTime(started).TotalMilliseconds, source,
                time.GetUtcNow(), properties));
            throw;
        }

        SelfEmittedUsage.TrackOk(
            events, scope, time, started, UsageEventNames.ItemVideoYouTubeDeleted, currentUser.Id, source, video.ProjectId, properties, UsageSurface.Mcp);
        return gone;
    }

    private static string Preview(PublishedVideo video, TimeZoneInfo zone)
    {
        var watchers = video.Privacy switch
        {
            YouTubeVisibility.Public => "public: anyone can watch it",
            YouTubeVisibility.Unlisted => "unlisted: anyone with the link can watch it",
            _ => "private: only people given access on YouTube can watch it",
        };
        var file = video.FileKept
            ? $"The MP4 stays on the item as {video.FileName}."
            : "The MP4 is no longer attached here, so this copy can't be published again.";
        var which = video.Source switch
        {
            PublishedVideoSource.SprintDemo => "This is the sprint's current demo. ",
            PublishedVideoSource.FeatureDemo => "This is the Feature's current demo. ",
            PublishedVideoSource.ReplacedSprintDemo or PublishedVideoSource.ReplacedFeatureDemo => "This is an older video of the demo, replaced when it was remade. ",
            _ => string.Empty,
        };
        return $"Preview: would delete \"{video.Title}\" ({video.Url}) from YouTube. {which}It is {watchers}. It was published on {DisplayDate.DayYear(video.PublishedAt, zone)}. "
            + $"YouTube can't undo a delete: the video's views, comments and link are lost. {file} "
            + "To hide it in a way that can be undone, use set_video_visibility with private instead. "
            + "Nothing was deleted; call delete_video again with the same arguments and the `plan` value from the JSON below to delete it.";
    }
}
