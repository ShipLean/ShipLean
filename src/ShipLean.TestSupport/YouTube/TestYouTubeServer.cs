using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Demos;

namespace ShipLean.TestSupport.YouTube;

// A stand-in for Google's OAuth and YouTube Data API v3 on Kestrel at http://127.0.0.1:<free port>: token, revoke, channels,
// the resumable upload, videos.list, videos.update, videos.delete, thumbnails.set and playlistItems.insert. Point GoogleYouTubeClient at it with services.Configure<YouTubeEndpoints>
// (Authorization, Token, Revoke, Api, Upload), and dispose it at teardown. It answers the request shapes in Google's
// documentation as the client under test was written to read them; it does not prove Google behaves the same.
public sealed class TestYouTubeServer : IAsyncDisposable
{
    public const string FullScope = "https://www.googleapis.com/auth/youtube.force-ssl";

    public const string NarrowScopeValue = "https://www.googleapis.com/auth/youtube.upload";

    public const string ChannelId = "UC-test-channel";

    public const string ChannelTitle = "Test channel";

    private static readonly string[] RecordedHeaders = ["Authorization", "Content-Type", "Content-Length", "X-Upload-Content-Length", "X-Upload-Content-Type"];

    private delegate Task<(string? Body, long Bytes, int Reads, long Largest)> Handler(HttpRequest request, HttpResponse response, CancellationToken ct);

    private readonly WebApplication _app;
    private readonly ConcurrentQueue<TestYouTubeCall> _calls = new();
    private readonly ConcurrentDictionary<string, bool> _refreshTokens = new();
    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, JsonElement>> _videos = new();
    private readonly ConcurrentDictionary<string, string> _sessions = new();
    private int _sequence;
    private long _uploadedBytes;

    private TestYouTubeServer(WebApplication app)
    {
        _app = app;
    }

    public string BaseUrl { get; private set; } = string.Empty;

    public string Authorization => $"{BaseUrl}/o/oauth2/v2/auth";

    public string Token => $"{BaseUrl}/token";

    public string Revoke => $"{BaseUrl}/revoke";

    public string Api => $"{BaseUrl}/youtube/v3";

    public string Upload => $"{BaseUrl}/upload/youtube/v3";

    // Every later upload and videos.update gets this visibility, whatever the request said.
    public YouTubeVisibility? ForcedVisibility { get; set; }

    // Every later upload start answers 403 quotaExceeded.
    public bool QuotaExceeded { get; set; }

    // Every later token request answers 400 invalid_grant, its description quoting the refresh token the way a careless server might.
    public bool Revoked { get; set; }

    // The next token responses grant only youtube.upload.
    public bool NarrowScope { get; set; }

    // When set, the token responses name exactly this scope string (space-delimited, as Google sends it).
    public string? Scope { get; set; }

    // Revoke answers 400.
    public bool RevokeFails { get; set; }

    // The code exchange gives no refresh token (a second consent without prompt=consent does that).
    public bool OmitRefreshToken { get; set; }

    // The channels answer carries no snippet title (the channel id alone).
    public bool OmitChannelTitle { get; set; }

    // The channels answer promises more bytes than it sends, then drops the connection.
    public bool DropChannelBody { get; set; }

    // thumbnails.set answers 403 forbidden, as YouTube does for a channel that can't use custom thumbnails yet.
    public bool ThumbnailsForbidden { get; set; }

    // The playlist the channel has; playlistItems.insert answers 404 playlistNotFound for any other id.
    public const string Playlist = "PLtest-playlist";

    // videos.list leaves the status out even when asked for it.
    public bool OmitVideoStatus { get; set; }

    // videos.update and videos.delete answer this status and reason instead of doing anything.
    public (int Status, string Reason)? ChangeRefusal { get; set; }

    // The upload start answers a Location at this address instead of its own session address.
    public string? SessionLocationOverride { get; set; }

    // Bytes received by the upload PUTs so far; a test reads it from inside a source stream to see the body is streamed.
    public long UploadedBytes => Interlocked.Read(ref _uploadedBytes);

    public IReadOnlyList<TestYouTubeCall> Calls => [.. _calls];

    public static async Task<TestYouTubeServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var self = new TestYouTubeServer(app);
        self.Map(app);
        await app.StartAsync();
        self.BaseUrl = $"http://127.0.0.1:{new Uri(app.Urls.First()).Port}";
        return self;
    }

    // The video's whole status as YouTube holds it, containsSyntheticMedia included, which videos.list never gives.
    public IReadOnlyDictionary<string, JsonElement> StatusOf(string videoId) => _videos[videoId];

    // Sets one field of a video's status, as something done outside ShipLean would.
    public void SetStatus(string videoId, string name, object value) =>
        _videos[videoId] = new Dictionary<string, JsonElement>(_videos[videoId]) { [name] = JsonSerializer.SerializeToElement(value) };

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private void Map(WebApplication app)
    {
        app.MapPost("/token", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, TokenAsync));
        app.MapPost("/revoke", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, RevokeAsync));
        app.MapGet("/youtube/v3/channels", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, ChannelsAsync));
        app.MapPost("/upload/youtube/v3/videos", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, StartUploadAsync));
        app.MapPut("/upload/youtube/v3/videos", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, PutUploadAsync));
        app.MapGet("/youtube/v3/videos", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, ListVideoAsync));
        app.MapPut("/youtube/v3/videos", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, UpdateVideoAsync));
        app.MapDelete("/youtube/v3/videos", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, DeleteVideoAsync));
        app.MapPost("/upload/youtube/v3/thumbnails/set", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, SetThumbnailAsync));
        app.MapPost("/youtube/v3/playlistItems", async (HttpRequest request, HttpResponse response, CancellationToken ct) => await Record(request, response, ct, InsertPlaylistItemAsync));
    }

    private async Task Record(HttpRequest request, HttpResponse response, CancellationToken ct, Handler handler)
    {
        var (body, bytes, reads, largest) = await handler(request, response, ct);
        _calls.Enqueue(new TestYouTubeCall(
            request.Method,
            request.Path.Value!,
            request.Query.ToDictionary(pair => pair.Key, pair => pair.Value.ToString()),
            RecordedHeaders.Where(name => request.Headers.ContainsKey(name)).ToDictionary(name => name, name => request.Headers[name].ToString()),
            body,
            bytes,
            reads,
            largest));
    }

    private async Task<(string?, long, int, long)> TokenAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        // Google's token endpoint takes a form body: grant_type, client_id and client_secret always; code and redirect_uri for the
        // code grant; refresh_token for the refresh grant.
        if (!request.HasFormContentType)
        {
            await OAuthError(response, ct, 400, "invalid_request", "Content-Type must be application/x-www-form-urlencoded.");
            return (null, 0, 0, 0);
        }

        var form = await request.ReadFormAsync(ct);
        var raw = string.Join('&', form.Select(pair => $"{pair.Key}={pair.Value}"));
        var grant = form["grant_type"].ToString();
        var refresh = form["refresh_token"].ToString();
        var required = grant switch
        {
            "authorization_code" => new[] { "client_id", "client_secret", "code", "redirect_uri" },
            "refresh_token" => ["client_id", "client_secret", "refresh_token"],
            _ => null,
        };
        if (required is null)
        {
            await OAuthError(response, ct, 400, "unsupported_grant_type", "Only authorization_code and refresh_token are supported.");
            return (raw, 0, 0, 0);
        }

        if (required.FirstOrDefault(name => string.IsNullOrEmpty(form[name])) is { } missing)
        {
            await OAuthError(response, ct, 400, "invalid_request", $"Missing required parameter: {missing}");
            return (raw, 0, 0, 0);
        }

        if (Revoked || (grant == "refresh_token" && !_refreshTokens.ContainsKey(refresh)))
        {
            await Json(response, ct, 400, new { error = "invalid_grant", error_description = $"Token {refresh} has been expired or revoked." });
            return (raw, 0, 0, 0);
        }

        var n = Interlocked.Increment(ref _sequence);
        var body = new Dictionary<string, object>
        {
            ["access_token"] = $"access-{n}",
            ["expires_in"] = 3599,
            ["scope"] = Scope ?? (NarrowScope ? NarrowScopeValue : FullScope),
            ["token_type"] = "Bearer",
        };
        if (grant == "authorization_code" && !OmitRefreshToken)
        {
            var issued = $"refresh-{n}";
            _refreshTokens[issued] = true;
            body["refresh_token"] = issued;
        }

        await Json(response, ct, 200, body);
        return (raw, 0, 0, 0);
    }

    private async Task<(string?, long, int, long)> RevokeAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        // Google's revoke endpoint takes the token as a form field.
        var form = request.HasFormContentType ? await request.ReadFormAsync(ct) : null;
        var token = form?["token"].ToString() ?? string.Empty;
        if (token.Length == 0)
        {
            await OAuthError(response, ct, 400, "invalid_request", "Missing required parameter: token");
            return (null, 0, 0, 0);
        }

        if (RevokeFails)
        {
            await Json(response, ct, 400, new { error = "invalid_token", error_description = $"Token {token} could not be revoked." });
            return ($"token={token}", 0, 0, 0);
        }

        _refreshTokens.TryRemove(token, out _);
        response.StatusCode = 200;
        return ($"token={token}", 0, 0, 0);
    }

    private async Task<(string?, long, int, long)> ChannelsAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        // channels.list needs the bearer token, part, and exactly one filter; this stub only knows mine=true.
        if (await RefusedAsync(request, response, ct, "part", "mine"))
        {
            return (null, 0, 0, 0);
        }

        if (request.Query["mine"] != "true")
        {
            await ApiError(response, ct, 400, "invalidFilter", "channels.list in this stub filters only by mine=true.");
            return (null, 0, 0, 0);
        }

        if (DropChannelBody)
        {
            response.StatusCode = 200;
            response.ContentType = "application/json";
            response.ContentLength = 4096;
            await response.WriteAsync("{\"items\":[", ct);
            await response.Body.FlushAsync(ct);
            request.HttpContext.Abort();
            return (null, 0, 0, 0);
        }

        var item = new Dictionary<string, object> { ["id"] = ChannelId };
        if (Parts(request).Contains("snippet"))
        {
            item["snippet"] = OmitChannelTitle ? new Dictionary<string, object>() : new Dictionary<string, object> { ["title"] = ChannelTitle };
        }

        await Json(response, ct, 200, new { items = new[] { item } });
        return (null, 0, 0, 0);
    }

    private async Task<(string?, long, int, long)> StartUploadAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(ct);
        if (await RefusedAsync(request, response, ct, "uploadType", "part"))
        {
            return (body, 0, 0, 0);
        }

        if (request.Query["uploadType"] != "resumable")
        {
            await ApiError(response, ct, 400, "invalidUploadType", "This stub takes only uploadType=resumable.");
            return (body, 0, 0, 0);
        }

        if (QuotaExceeded)
        {
            await Json(response, ct, 403, new { error = new { code = 403, message = "The request cannot be completed because you have exceeded your quota.", errors = new[] { new { reason = "quotaExceeded", domain = "youtube.quota" } } } });
            return (body, 0, 0, 0);
        }

        var id = Interlocked.Increment(ref _sequence);
        var requested = JsonDocument.Parse(body).RootElement.GetProperty("status").GetProperty("privacyStatus").GetString()!;
        _sessions[$"s{id}"] = requested;
        response.Headers.Location = SessionLocationOverride ?? $"{Upload}/videos?uploadType=resumable&upload_id=s{id}";
        response.StatusCode = 200;
        return (body, 0, 0, 0);
    }

    private async Task<(string?, long, int, long)> PutUploadAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        if (await RefusedAsync(request, response, ct, "upload_id"))
        {
            return (null, 0, 0, 0);
        }

        var session = request.Query["upload_id"].ToString();
        if (!_sessions.TryRemove(session, out var requested))
        {
            await Json(response, ct, 404, new { error = new { code = 404, errors = new[] { new { reason = "notFound" } } } });
            return (null, 0, 0, 0);
        }

        var buffer = new byte[256 * 1024];
        long total = 0;
        long largest = 0;
        var reads = 0;
        int read;
        while ((read = await request.Body.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            reads++;
            largest = Math.Max(largest, read);
            Interlocked.Add(ref _uploadedBytes, read);
        }

        var videoId = $"video-{Interlocked.Increment(ref _sequence)}";
        var privacy = ForcedVisibility?.ToString().ToLowerInvariant() ?? requested;
        _videos[videoId] = JsonSerializer.SerializeToElement(new
        {
            uploadStatus = "processed",
            privacyStatus = privacy,
            license = "creativeCommon",
            embeddable = true,
            publicStatsViewable = true,
            madeForKids = false,
            selfDeclaredMadeForKids = false,
        }).EnumerateObject().ToDictionary(field => field.Name, field => field.Value);
        await Json(response, ct, 201, new { id = videoId, status = new { privacyStatus = privacy } });
        return (null, total, reads, largest);
    }

    private async Task<(string?, long, int, long)> ListVideoAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        // videos.list answers only the parts it was asked for.
        if (await RefusedAsync(request, response, ct, "part", "id"))
        {
            return (null, 0, 0, 0);
        }

        var id = request.Query["id"].ToString();
        var items = new List<Dictionary<string, object>>();
        if (_videos.TryGetValue(id, out var status))
        {
            var item = new Dictionary<string, object> { ["id"] = id };
            if (Parts(request).Contains("status") && !OmitVideoStatus)
            {
                item["status"] = Answered(status);
            }

            items.Add(item);
        }

        await Json(response, ct, 200, new { items });
        return (null, 0, 0, 0);
    }

    private async Task<(string?, long, int, long)> DeleteVideoAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        if (await RefusedAsync(request, response, ct, "id"))
        {
            return (null, 0, 0, 0);
        }

        if (ChangeRefusal is { } refusal)
        {
            await ApiError(response, ct, refusal.Status, refusal.Reason, "The video could not be deleted.");
        }
        else if (_videos.TryRemove(request.Query["id"].ToString(), out _))
        {
            response.StatusCode = 204;
        }
        else
        {
            await ApiError(response, ct, 404, "videoNotFound", "The video could not be found.");
        }

        return (null, 0, 0, 0);
    }

    private static Dictionary<string, JsonElement> Answered(IReadOnlyDictionary<string, JsonElement> status) =>
        status.Where(field => field.Key != "containsSyntheticMedia").ToDictionary(field => field.Key, field => field.Value);

    // videos.update with part=status: {"id":…,"status":{…}}. embeddable, publicStatsViewable and license go back to their
    // defaults when left out. selfDeclaredMadeForKids and containsSyntheticMedia keep their value, as the read-only fields do.
    private async Task<(string?, long, int, long)> UpdateVideoAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(ct);
        if (await RefusedAsync(request, response, ct, "part"))
        {
            return (body, 0, 0, 0);
        }

        if (!Parts(request).SequenceEqual(["status"]))
        {
            await ApiError(response, ct, 400, "unexpectedPart", "This stub updates only part=status.");
            return (body, 0, 0, 0);
        }

        var video = JsonDocument.Parse(body).RootElement.Clone();
        if (!video.TryGetProperty("id", out var id) || !video.TryGetProperty("status", out var sent))
        {
            await ApiError(response, ct, 400, "required", "Required: id and status.");
            return (body, 0, 0, 0);
        }

        if (ChangeRefusal is { } refusal)
        {
            await ApiError(response, ct, refusal.Status, refusal.Reason, "The video could not be updated.");
        }
        else if (!_videos.TryGetValue(id.GetString()!, out var current))
        {
            await ApiError(response, ct, 404, "videoNotFound", "The video could not be found.");
        }
        else
        {
            var updated = Replaced(current, sent);
            _videos[id.GetString()!] = updated;
            await Json(response, ct, 200, new { id = id.GetString(), status = Answered(updated) });
        }

        return (body, 0, 0, 0);
    }

    private Dictionary<string, JsonElement> Replaced(IReadOnlyDictionary<string, JsonElement> current, JsonElement sent)
    {
        var updated = new Dictionary<string, JsonElement>(current);
        updated["embeddable"] = JsonSerializer.SerializeToElement(false);
        updated["publicStatsViewable"] = JsonSerializer.SerializeToElement(false);
        updated["license"] = JsonSerializer.SerializeToElement("youtube");
        updated.Remove("publishAt");
        foreach (var field in sent.EnumerateObject())
        {
            updated[field.Name] = field.Value;
        }

        if (ForcedVisibility is { } forced)
        {
            updated["privacyStatus"] = JsonSerializer.SerializeToElement(forced.ToString().ToLowerInvariant());
        }

        return updated;
    }

    // thumbnails.set: the image is the whole body (uploadType=media), a PNG or JPEG.
    private async Task<(string?, long, int, long)> SetThumbnailAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, ct);
        if (await RefusedAsync(request, response, ct, "videoId"))
        {
            return (null, body.Length, 0, 0);
        }

        if (request.ContentType is not ("image/png" or "image/jpeg"))
        {
            await ApiError(response, ct, 400, "mediaBodyRequired", "The thumbnail must be image/png or image/jpeg.");
        }
        else if (ThumbnailsForbidden)
        {
            await ApiError(response, ct, 403, "forbidden", "The authenticated user doesn't have permissions to upload and set custom video thumbnails.");
        }
        else if (!_videos.ContainsKey(request.Query["videoId"].ToString()))
        {
            await ApiError(response, ct, 404, "videoNotFound", "The video could not be found.");
        }
        else
        {
            await Json(response, ct, 200, new { items = new[] { new { @default = new { url = "https://i.ytimg.test/default.jpg" } } } });
        }

        return (null, body.Length, 0, 0);
    }

    // playlistItems.insert with part=snippet: {"snippet":{"playlistId":…,"resourceId":{"kind":"youtube#video","videoId":…}}}.
    private async Task<(string?, long, int, long)> InsertPlaylistItemAsync(HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(ct);
        if (await RefusedAsync(request, response, ct, "part"))
        {
            return (body, 0, 0, 0);
        }

        var snippet = JsonDocument.Parse(body).RootElement.GetProperty("snippet");
        var playlistId = snippet.GetProperty("playlistId").GetString() ?? string.Empty;
        var videoId = snippet.GetProperty("resourceId").GetProperty("videoId").GetString() ?? string.Empty;
        if (playlistId != Playlist)
        {
            await ApiError(response, ct, 404, "playlistNotFound", "The playlist could not be found.");
        }
        else if (!_videos.ContainsKey(videoId))
        {
            await ApiError(response, ct, 404, "videoNotFound", "The video could not be found.");
        }
        else
        {
            await Json(response, ct, 200, new { id = $"item-{Interlocked.Increment(ref _sequence)}", snippet = new { playlistId } });
        }

        return (body, 0, 0, 0);
    }

    private static string[] Parts(HttpRequest request) => request.Query["part"].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Google answers 401 when the bearer token is missing and 400 when a required parameter is. True when it has refused.
    private static async Task<bool> RefusedAsync(HttpRequest request, HttpResponse response, CancellationToken ct, params string[] required)
    {
        var authorization = request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.Ordinal) || authorization.Length <= "Bearer ".Length)
        {
            await ApiError(response, ct, 401, "authError", "Login Required.");
            return true;
        }

        if (required.FirstOrDefault(name => string.IsNullOrEmpty(request.Query[name])) is { } missing)
        {
            await ApiError(response, ct, 400, "required", $"Required parameter: {missing}");
            return true;
        }

        return false;
    }

    private static Task ApiError(HttpResponse response, CancellationToken ct, int status, string reason, string message) =>
        Json(response, ct, status, new { error = new { code = status, message, errors = new[] { new { reason, message } } } });

    private static Task OAuthError(HttpResponse response, CancellationToken ct, int status, string error, string description) =>
        Json(response, ct, status, new { error, error_description = description });

    private static async Task Json(HttpResponse response, CancellationToken ct, int status, object body)
    {
        response.StatusCode = status;
        response.ContentType = "application/json";
        await response.WriteAsync(JsonSerializer.Serialize(body), ct);
    }
}
