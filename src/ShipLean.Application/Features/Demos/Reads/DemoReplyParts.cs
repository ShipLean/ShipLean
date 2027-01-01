using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Markdown;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Features.Demos.Reads;

// The parts a sprint's demo and a Feature's demo show alike: the run, the video, the chapters, the script and YouTube. Labels are in the viewer's zone.
internal sealed class DemoReplyParts(IAttachmentStore attachments, MarkdownRenderer renderer, TimeZoneInfo zone, DateTimeOffset now)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Only live files of the demo's own item: a pointer to an archived file, or to another item's, reads as no file.
    public static async Task<IReadOnlyDictionary<Guid, DemoFileRow>> FilesAsync(NpgsqlConnection connection, IDemoRow row, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. new[] { row.VideoAttachmentId, row.ScriptAttachmentId, row.ChaptersAttachmentId, row.ThumbnailAttachmentId }.OfType<Guid>()];
        if (row.DemoWorkItemId is not { } itemId || ids.Length == 0)
        {
            return new Dictionary<Guid, DemoFileRow>();
        }

        return (await connection.QueryAsync<DemoFileRow>(new CommandDefinition(
            "SELECT id, name, size_bytes AS sizeBytes FROM attachment WHERE id = ANY(@ids) AND work_item_id = @itemId AND archived_at IS NULL",
            new { ids, itemId }, cancellationToken: cancellationToken))).ToDictionary(f => f.Id);
    }

    // The project connection's last-delivery warning, whenever one is set.
    public static async Task<string?> ConnectionWarningAsync(
        IProjectAgentSettings agentSettings, IAgentConnectionWarnings warnings, Guid projectId, CancellationToken cancellationToken)
        => (await agentSettings.GetAsync(projectId, cancellationToken)).ConnectionId is { } connectionId
            ? await warnings.ForConnectionAsync(connectionId, cancellationToken)
            : null;

    // sayJustNow: a request under a minute old reads "Requested just now".
    public SprintDemoRunDto? Run(IDemoRow row, SprintDemoSessionRow? session, bool sayJustNow)
    {
        // The three come from one join, so they are set together.
        if (row is not { ItemKey: { } key, ItemTitle: { } title, ItemType: { } type })
        {
            return null;
        }

        var state = session is null ? null : SessionStateOf(session);
        var requested = RequestedLabel(row.RequestedAt, sayJustNow);
        var requestedBy = row.RequestedAt is not null && row.RequestedByName is { } name ? $"{requested} by {name}" : null;
        return new SprintDemoRunDto(
            key,
            $"/p/{row.ProjectKey}/items/{key}",
            state,
            requested,
            ExpiryLabel(row.UploadExpiresAt),
            title,
            Enum.Parse<WorkItemTypeId>(type, ignoreCase: true),
            requestedBy);
    }

    public SprintDemoVideoDto? Video(IDemoRow row, IReadOnlyDictionary<Guid, DemoFileRow> files)
    {
        if (row.VideoAttachmentId is not { } id || !files.TryGetValue(id, out var file))
        {
            return null;
        }

        var duration = row.DurationSeconds ?? 0m;
        return new SprintDemoVideoDto(
            id,
            $"/api/attachments/{id}/content",
            file.Name,
            file.SizeBytes,
            duration,
            SprintDemoLabels.Duration(duration),
            row.DeliveredAt is { } delivered ? $"Delivered {DisplayDate.DayAt(delivered, now, zone)}" : string.Empty,
            row.ThumbnailAttachmentId is { } thumbnail && files.ContainsKey(thumbnail) ? $"/api/attachments/{thumbnail}/content" : null);
    }

    // A missing, archived or unreadable chapters file is no chapters and no analytics value, not an error.
    public async Task<DemoChaptersJson?> ChaptersFileAsync(IDemoRow row, IReadOnlyDictionary<Guid, DemoFileRow> files, CancellationToken cancellationToken)
    {
        var text = await ReadTextAsync(row.ChaptersAttachmentId, files, cancellationToken);
        if (text is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<DemoChaptersJson>(text, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IReadOnlyList<DemoChapterJson> ChaptersOf(DemoChaptersJson? file) => file?.Chapters?.Where(c => c is not null).ToList() ?? [];

    public static IReadOnlyList<SprintDemoChapterDto> ChapterDtos(IReadOnlyList<DemoChapterJson> chapters)
        => [.. chapters.Select(c => new SprintDemoChapterDto(c.Title, c.StartSeconds, SprintDemoLabels.Duration(c.StartSeconds), c.FeatureKey))];

    // What the demo says it leaves out or shows only in pictures, for a demo the page calls ready. A file stored before uploads said so has no features, and gets no notices.
    public static async Task<IReadOnlyList<DemoNoticeDto>> NoticesAsync(NpgsqlDataSource dataSource, IDemoRow row, DemoChaptersJson? file, CancellationToken cancellationToken)
    {
        if (file?.Features is not { } features)
        {
            return [];
        }

        var notices = new List<DemoNoticeDto>();
        var notFilmed = features.Where(f => f is { ScreensChanged: true, Clips: 0 }).ToLookup(f => f.Pictures > 0);
        var inPictures = await NotFilmedAsync(dataSource, row.ProjectId, [.. notFilmed[true]], cancellationToken);
        if (inPictures.Count > 0)
        {
            notices.Add(new DemoNoticeDto(SprintDemoLabels.PicturesOnly(inPictures.Count), inPictures));
        }

        // Only a file stored before uploads had to show every screen.
        var leftOut = await NotFilmedAsync(dataSource, row.ProjectId, [.. notFilmed[false]], cancellationToken);
        if (leftOut.Count > 0)
        {
            notices.Add(new DemoNoticeDto(SprintDemoLabels.ScreensLeftOut(leftOut.Count), leftOut));
        }

        // The pointer, not the file: a thumbnail deleted since did come with the demo.
        if (row.ThumbnailAttachmentId is null)
        {
            notices.Add(new DemoNoticeDto(SprintDemoLabels.NoThumbnail, []));
        }

        return notices;
    }

    // One line for each Feature, in the file's order, by the title it has now; an item in a removed state is left out.
    private static async Task<IReadOnlyList<string>> NotFilmedAsync(
        NpgsqlDataSource dataSource, Guid projectId, IReadOnlyList<DemoFeatureScreensJson> notFilmed, CancellationToken cancellationToken)
    {
        if (notFilmed.Count == 0)
        {
            return [];
        }

        string[] keys = [.. notFilmed.Select(f => f.Key)];
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var titles = (await connection.QueryAsync<(string Key, string Title)>(new CommandDefinition(
            """
            SELECT w.key, w.title FROM work_item w JOIN state st ON st.id = w.state_id
            WHERE w.project_id = @projectId AND w.key = ANY(@keys) AND st.category <> 'removed'
            """,
            new { projectId, keys }, cancellationToken: cancellationToken))).ToDictionary(t => t.Key, t => t.Title);
        return [.. notFilmed.Where(f => titles.ContainsKey(f.Key)).Select(f => $"{titles[f.Key]}: {f.NoClipsReason}")];
    }

    public async Task<string?> ScriptAsync(IDemoRow row, IReadOnlyDictionary<Guid, DemoFileRow> files, CancellationToken cancellationToken)
    {
        var text = await ReadTextAsync(row.ScriptAttachmentId, files, cancellationToken);
        return text is null ? null : renderer.RenderFile(text).Html;
    }

    // ready: the page calls the demo ready. Not while a remake is working or has failed over an old video, and only for a video that is up (a deleted one
    // keeps its warning in the row).
    public SprintDemoYouTubeDto YouTube(IDemoRow row, bool ready)
    {
        var state = Enum.Parse<YouTubeDemoState>(row.YouTubeState, ignoreCase: true);
        // No watch or embed address, so the page plays the kept file.
        if (state == YouTubeDemoState.Deleted)
        {
            var deleted = $"{DisplayDate.DayAt(row.YouTubeDeletedAt!.Value, now, zone)} by {row.YouTubeDeletedByName}";
            return new SprintDemoYouTubeDto(state, null, null, null, null, deleted);
        }

        if (state != YouTubeDemoState.Published || string.IsNullOrEmpty(row.YouTubeVideoId))
        {
            return new SprintDemoYouTubeDto(state, null, null, null, state == YouTubeDemoState.Failed ? row.YouTubeFailure : null);
        }

        var privacy = row.YouTubePrivacy is null ? (YouTubeVisibility?)null : Enum.Parse<YouTubeVisibility>(row.YouTubePrivacy, ignoreCase: true);
        var id = Uri.EscapeDataString(row.YouTubeVideoId);
        return new SprintDemoYouTubeDto(
            state,
            $"https://www.youtube.com/watch?v={id}",
            privacy == YouTubeVisibility.Private ? null : $"https://www.youtube-nocookie.com/embed/{id}",
            privacy,
            null,
            Warning: ready ? row.YouTubeWarning : null);
    }

    private string RequestedLabel(DateTimeOffset? requestedAt, bool sayJustNow)
    {
        if (requestedAt is not { } at)
        {
            return "Not requested yet";
        }

        return sayJustNow && now - at < TimeSpan.FromMinutes(1) ? "Requested just now" : $"Requested {DisplayDate.DayAt(at, now, zone)}";
    }

    private static string SessionStateOf(SprintDemoSessionRow session) => session.Live ? session.State : "ended";

    private string? ExpiryLabel(DateTimeOffset? expires)
    {
        if (expires is not { } at)
        {
            return null;
        }

        return at <= now ? $"Link expired {DisplayDate.DayAt(at, now, zone)}" : $"Link valid until {DisplayDate.DayAt(at, now, zone)}";
    }

    private async Task<string?> ReadTextAsync(Guid? id, IReadOnlyDictionary<Guid, DemoFileRow> files, CancellationToken cancellationToken)
    {
        if (id is not { } attachmentId || !files.ContainsKey(attachmentId))
        {
            return null;
        }

        try
        {
            var (_, content) = await attachments.OpenAsync(attachmentId, cancellationToken);
            await using (content.Content)
            {
                using var reader = new StreamReader(content.Content, new UTF8Encoding(false, true));
                return await reader.ReadToEndAsync(cancellationToken);
            }
        }
        catch (ApiException failure) when (failure.Code == ApiErrorCodes.NotFound)
        {
            return null;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
