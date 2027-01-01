using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Videos;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Features.Mcp.Tools.Settings;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// Publishes a video the agent made (a research finding, a walkthrough) from any work item to the project's YouTube channel. It goes out on a public channel,
// so it previews first. Applied, it hands back a one-use upload link; the upload attaches the MP4 to the item and ItemVideoYouTubePublisher sends it.
[McpServerToolType]
internal sealed class PublishVideoTool(
    ItemResolver items, CaptureSupport support, PlanEnvelope envelope, IYouTubeConnections connections, IItemVideos videos, ICurrentAgent agent)
{
    private const string PlanKind = "publish_video";

    [McpServerTool(Name = "publish_video"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Publish a video you made, such as research findings or a walkthrough, from a work item (a Story or a Feature, say) to the project's YouTube channel. Not for sprint demos or Feature demos: use create_sprint_demo or create_feature_demo. YouTube can't swap a video's file, so to replace one, publish the new video, then delete the old one with delete_video. Without `plan` it only previews and writes nothing. Call again with the same arguments and the `plan` it returned to get a one-use upload link and the curl command that sends the MP4 (up to max_video_bytes). The upload attaches the video to the item, and ShipLean sends it to YouTube within a minute; get_work_item then shows its YouTube link on the attachment. Each video uses one of the 100 uploads a day the instance's Google project has. The project needs a connected channel. Publish only when the person you work for asks. The upload link is valid for 24 hours and works once: never write it in a comment or a file. Optional: tags, a category, the video's language and a playlist; and thumbnail true for a second one-use link (thumbnail_command) for a PNG or JPEG thumbnail (1280x720 is best, at most 2 MB). A video that asked for a thumbnail waits for it before it goes to YouTube, so upload both. A thumbnail or playlist YouTube refuses doesn't stop the video: get_work_item shows it as the attachment's youtube warning.")]
    public async Task<CallToolResult> PublishVideo(
        [Description("The item's key, such as SHIP-12.")] string key,
        [Description("The video's YouTube title, 1 to 100 characters, no < or >.")] string title,
        [Description("The video's YouTube description, at most 5000 bytes, no < or >. Put chapters in it as lines like 0:00 Intro, the first at 0:00.")] string? description = null,
        [Description("public, unlisted or private. Leave it out for the channel's visibility.")] string? visibility = null,
        [Description("YouTube tags, such as [\"saved cards\", \"checkout\"]. At most 500 characters together (a comma between tags, and quotes around a tag with a space, count); no <, > or commas.")] IReadOnlyList<string>? tags = null,
        [Description("The YouTube category: film_and_animation, autos_and_vehicles, music, pets_and_animals, sports, travel_and_events, gaming, people_and_blogs, comedy, entertainment, news_and_politics, howto_and_style, education, science_and_technology or nonprofits_and_activism. Leave it out for YouTube's default.")] string? category = null,
        [Description("The language the title, description and audio are in, as a code such as en, th or pt-BR.")] string? language = null,
        [Description("A playlist on the project's channel to add the video to: the part of the playlist's address after list=.")] string? playlist_id = null,
        [Description("true for a second one-use link to upload a custom thumbnail (PNG or JPEG, at most 2 MB). YouTube takes custom thumbnails only from a channel whose phone number is verified.")] bool thumbnail = false,
        [Description("The plan a preview returned. Pass it with the same arguments to get the upload link.")] string? plan = null,
        CancellationToken cancellationToken = default)
    {
        var item = await items.ResolveAsync(key, ProjectRole.Member, field: "key", cancellationToken: cancellationToken);
        var channel = await connections.ReadAsync(item.ProjectId, cancellationToken);
        if (channel.Status == YouTubeConnectionStatus.Off)
        {
            throw ApiException.NotFound("YouTube is not set up on this instance.");
        }

        if (channel.Status != YouTubeConnectionStatus.Connected || channel.Visibility is not { } channelVisibility)
        {
            throw ApiException.Conflict(
                "The project has no connected YouTube channel. A project admin connects one in the browser (Project settings, Demos, Connect YouTube) and runs its check.");
        }

        var cleanTitle = ItemVideoText.Title(title);
        var cleanDescription = ItemVideoText.Description(description);
        var cleanTags = ItemVideoText.Tags(tags);
        YouTubeCategory? askedCategory = string.IsNullOrWhiteSpace(category) ? null : SettingsWire.Parse<YouTubeCategory>(category, "category");
        var cleanLanguage = ItemVideoText.Language(language);
        var cleanPlaylist = ItemVideoText.PlaylistId(playlist_id);
        YouTubeVisibility? asked = string.IsNullOrWhiteSpace(visibility) ? null : SettingsWire.Parse<YouTubeVisibility>(visibility, "visibility");
        var shown = SettingsWire.Of(asked ?? channelVisibility);
        var baseUrl = await support.BaseUrlAsync(cancellationToken);
        var project = await support.ProjectOfAsync(item, cancellationToken);
        var openUrl = McpOpenUrls.WorkItem(baseUrl, project.Key, item.Key);
        var fileName = ItemVideoText.FileName(cleanTitle);
        var shownCategory = askedCategory is { } c ? SettingsWire.Of(c) : null;
        var sealedPlan = new PublishVideoPlan(
            item.Id, cleanTitle, cleanDescription, shown, channel.ChannelTitle, string.Join('\n', cleanTags ?? []), shownCategory, cleanLanguage, cleanPlaylist, thumbnail);
        var extras = Extras(cleanTags, shownCategory, cleanLanguage, cleanPlaylist, thumbnail);

        if (plan is null)
        {
            return PlanningReply.Of(
                new PublishVideoResult(
                    project.Key, openUrl, false, item.Key, channel.ChannelTitle, cleanTitle, shown, fileName,
                    envelope.Seal(PlanKind, item.ProjectId, sealedPlan), (int)PlanEnvelope.Lifetime.TotalMinutes, null, null, null, null),
                $"Preview: would publish \"{cleanTitle}\" from {item.Key} to {channel.ChannelTitle} as {shown}{extras}, attached to the item as {fileName}. It uses one of the Google project's 100 uploads a day, shared by every channel on this instance. Nothing was written; call publish_video again with the same arguments and the `plan` value from the JSON below to get the upload link.");
        }

        if (envelope.Open<PublishVideoPlan>(PlanKind, plan, item.ProjectId) != sealedPlan)
        {
            throw ApiException.Validation(
                "The item, the text, the visibility, the tags, category, language, playlist or thumbnail, or the channel changed since the preview. Nothing was written. Preview again.",
                "plan");
        }

        if (RequestOrigin.HostIsClusterService(baseUrl))
        {
            throw ApiException.Validation(
                "There is no upload URL: the only host available is a cluster service name, which a laptop cannot open. Ask an admin to set base_url to the public origin.");
        }

        var link = await videos.CreateAsync(
            new NewItemVideo(
                item.Id, cleanTitle, cleanDescription, asked, baseUrl, AgentStamp.Of(agent) ?? "Agent", support.AgentAuthorizationId(),
                cleanTags, askedCategory is { } chosen ? ItemVideoText.CategoryId(chosen) : null, cleanLanguage, cleanPlaylist, thumbnail),
            cancellationToken);
        var command = $"curl --fail-with-body -T video.mp4 '{link.UploadUrl}'";
        var thumbnailCommand = link.ThumbnailUploadUrl is { } thumbnailUrl ? $"curl --fail-with-body -T thumbnail.png '{thumbnailUrl}'" : null;
        var expires = link.ExpiresAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        return PlanningReply.Of(
            new PublishVideoResult(
                project.Key, openUrl, true, item.Key, channel.ChannelTitle, cleanTitle, shown, link.FileName, null, null, link.UploadUrl, link.ExpiresAt, link.MaxVideoBytes, command,
                link.ThumbnailUploadUrl, link.MaxThumbnailBytes, thumbnailCommand),
            thumbnailCommand is null
                ? $"Run the command in the shell with the MP4's path in place of video.mp4, before {expires}; the link works once. ShipLean attaches it to {item.Key} as {link.FileName} and sends it to YouTube within a minute; get_work_item shows the link."
                : $"Run both commands in the shell before {expires}: command with the MP4's path in place of video.mp4, and thumbnail_command with the PNG's or JPEG's path in place of thumbnail.png. Each link works once. The video waits for its thumbnail, then ShipLean sends both to YouTube within a minute; get_work_item shows the link, and a warning if YouTube refused the thumbnail.");
    }

    // The preview's words for what goes with the video, such as ", with 2 tags, in category science_and_technology, in language th, added to playlist PL…".
    private static string Extras(IReadOnlyList<string>? tags, string? category, string? language, string? playlist, bool thumbnail)
    {
        var parts = new List<string>();
        if (tags is { Count: > 0 })
        {
            parts.Add(tags.Count == 1 ? "with 1 tag" : $"with {tags.Count} tags");
        }

        if (category is not null)
        {
            parts.Add($"in category {category}");
        }

        if (language is not null)
        {
            parts.Add($"in language {language}");
        }

        if (playlist is not null)
        {
            parts.Add($"added to playlist {playlist}");
        }

        if (thumbnail)
        {
            parts.Add("with a custom thumbnail it waits for");
        }

        return parts.Count == 0 ? string.Empty : ", " + string.Join(", ", parts);
    }
}
