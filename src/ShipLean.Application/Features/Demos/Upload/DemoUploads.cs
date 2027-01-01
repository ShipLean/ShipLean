using System.Security.Claims;
using System.Text;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Npgsql;
using ShipLean.Application.Images;
using ShipLean.Application.Markdown;
using ShipLean.Application.Uploads;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Upload;

// K8's protocol: POST api/uploads/demo?token= with chapters, script, thumbnail (optional) and video in that order. Nothing after the video is
// read. Any token that is not live, a member who is no longer one and a delivery that lost to a retry all answer the same 404. The token is claimed after
// the membership check and before a byte of the body is read, and given back on any failure so the URL can be retried until it expires. The token is never
// logged or put in an error: it is only ever an argument.
public sealed class DemoUploads(ITransferTokens tokens, IProjectAccess access, IDemoDelivery delivery, NpgsqlDataSource dataSource) : IDemoUploads
{
    private const string ScriptPart = "script";
    private const string ThumbnailPart = "thumbnail";
    private const string VideoPart = "video";
    private const string Order = "send chapters, script, thumbnail (optional) and video, in that order.";
    private const int MaxScriptBytes = MarkdownRenderer.MaxLength * 4;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public async Task<DemoUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
    {
        var grant = await tokens.FindAsync(TransferKind.Demo, token, cancellationToken) ?? throw NotValid();
        // The request acts as the token's user from here on (ICurrentUser reads the principal).
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "demo-token"));
        await RequireMemberAsync(grant, cancellationToken);
        if (!await tokens.ClaimAsync(token, cancellationToken))
        {
            throw NotValid();
        }

        try
        {
            return await ReadAndDeliverAsync(grant, token, request, cancellationToken);
        }
        catch
        {
            await tokens.ReleaseAsync(token, CancellationToken.None);
            throw;
        }
    }

    private static ApiException NotValid() => ApiException.NotFound("That upload link is not valid.");

    private async Task RequireMemberAsync(TransferGrant grant, CancellationToken cancellationToken)
    {
        try
        {
            await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
        }
        catch (ApiException refusal) when (refusal.Code == ApiErrorCodes.NotFound)
        {
            throw NotValid();
        }
    }

    private async Task<DemoUploadedDto> ReadAndDeliverAsync(TransferGrant grant, string token, HttpRequest request, CancellationToken cancellationToken)
    {
        var boundary = MultipartUpload.BoundaryOf(request) ?? throw ApiException.Validation("Send chapters, script and video as multipart/form-data.");
        // The delivery counts the video's bytes against its own limit, so Kestrel's cap (30 MB by default) is lifted, as for any upload.
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } cap)
        {
            cap.MaxRequestBodySize = null;
        }

        var reader = new MultipartReader(boundary, request.Body);
        var chapters = DemoChaptersFile.Parse(await ReadPartAsync(reader, DemoChaptersFile.Part, DemoChaptersFile.MaxBytes, cancellationToken));
        await RequireFeaturesAsync(grant.WorkItemId, chapters, cancellationToken);
        var script = ScriptOf(await ReadPartAsync(reader, ScriptPart, MaxScriptBytes, cancellationToken));
        // The reader only goes forward, so what comes after the script is read once and then taken as the thumbnail or as the video.
        var next = await NextSectionAsync(reader, cancellationToken);
        DemoThumbnail? thumbnail = null;
        if (next is not null && NameOf(next) == ThumbnailPart)
        {
            thumbnail = await ThumbnailOfAsync(next.Body, cancellationToken);
            next = await NextSectionAsync(reader, cancellationToken);
        }

        var section = Required(next, VideoPart);
        var video = await Mp4Sniff.CheckedAsync(section.Body, cancellationToken);
        try
        {
            return await delivery.DeliverAsync(new DemoDeliveryParts(grant, token, chapters, script, video, thumbnail), cancellationToken);
        }
        catch (ApiException superseded) when (superseded.Code == ApiErrorCodes.NotFound)
        {
            throw NotValid();
        }
    }

    private static async Task<byte[]> ReadPartAsync(MultipartReader reader, string name, int limit, CancellationToken cancellationToken)
    {
        var section = Required(await NextSectionAsync(reader, cancellationToken), name);
        return await MultipartUpload.ReadAllAsync(section.Body, limit, ApiException.Validation($"The {name} part is too large.", name), cancellationToken);
    }

    private static async Task<DemoThumbnail> ThumbnailOfAsync(Stream body, CancellationToken cancellationToken)
    {
        var tooLarge = ApiException.Validation($"The thumbnail can be at most {ItemVideoText.MaxThumbnailBytes / (1024 * 1024)} MB.", ThumbnailPart);
        var image = await MultipartUpload.ReadAllAsync(body, ItemVideoText.MaxThumbnailBytes, tooLarge, cancellationToken);
        return PhotoFormat.Sniff(image) is ("image/png" or "image/jpeg") and { } contentType
            ? new DemoThumbnail(contentType, image)
            : throw ApiException.Validation("The thumbnail must be a PNG or a JPEG.", ThumbnailPart);
    }

    // The next part, or null when the body has no more.
    private static async Task<MultipartSection?> NextSectionAsync(MultipartReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadNextSectionAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            throw MultipartUpload.Unreadable();
        }
        catch (IOException error) when (MultipartUpload.IsTruncation(error))
        {
            throw MultipartUpload.Unreadable();
        }
    }

    private static string? NameOf(MultipartSection section)
        => ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition) ? HeaderUtilities.RemoveQuotes(disposition.Name).Value : null;

    // The part, which must be the one named. A missing part and a part out of order are both named in the answer.
    private static MultipartSection Required(MultipartSection? section, string name)
    {
        if (section is null)
        {
            throw ApiException.Validation($"The {name} part is missing: {Order}", name);
        }

        var found = NameOf(section);
        return found == name
            ? section
            : throw ApiException.Validation($"Expected the {name} part next but found {found ?? "an unnamed part"}: {Order}", name);
    }

    private static string ScriptOf(byte[] bytes)
    {
        string script;
        try
        {
            script = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw ApiException.Validation("The script must be UTF-8 text.", ScriptPart);
        }

        if (string.IsNullOrWhiteSpace(script))
        {
            throw ApiException.Validation("The script is blank.", ScriptPart);
        }

        return script.Length > MarkdownRenderer.MaxLength
            ? throw ApiException.Validation($"The script is too long: {script.Length:N0} characters, the limit is {MarkdownRenderer.MaxLength:N0}.", ScriptPart)
            : script;
    }

    private async Task RequireFeaturesAsync(Guid workItemId, DemoChaptersJson chapters, CancellationToken cancellationToken)
    {
        // Every chapter's featureKey has an entry here, so these are all the keys the file names.
        string[] keys = [.. chapters.Features!.Select(f => f.Key)];
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var own = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT f.key FROM feature_demo d JOIN work_item f ON f.id = d.feature_id WHERE d.work_item_id = @workItemId", new { workItemId }, cancellationToken: cancellationToken));
        if (own is not null && !keys.Contains(own))
        {
            throw DemoChaptersFile.FeaturesRefused($"The features list has no entry for {own}, the Feature this demo is about.");
        }

        var live = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT w.key FROM work_item w JOIN state s ON s.id = w.state_id JOIN work_item demo ON demo.project_id = w.project_id WHERE demo.id = @workItemId AND w.key = ANY(@keys) AND s.category <> 'removed'",
            new { workItemId, keys }, cancellationToken: cancellationToken))).ToHashSet();
        // The demo's own Feature must be listed even when it was removed after the demo was asked for, so it is never refused here.
        if (keys.FirstOrDefault(key => key != own && !live.Contains(key)) is { } missing)
        {
            throw DemoChaptersFile.FeaturesRefused(
                $"{missing} is not a live item of this project. Take it out of the features list, and take the featureKey off any chapter that names it.");
        }
    }
}
