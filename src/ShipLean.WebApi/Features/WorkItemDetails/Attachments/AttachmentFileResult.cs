using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using Microsoft.Net.Http.Headers;

namespace ShipLean.WebApi.Features.WorkItemDetails.Attachments;

// The stored content type, no sniffing, and a sandbox policy for any client that renders it anyway. A download is always an
// attachment (never rendered in our origin); only an image (a stored image type) is served inline, so <img> and a direct
// visit show it, and an SVG there still runs under the sandbox.
internal sealed class AttachmentFileResult(Stream content, string contentType, string name, bool inline, Guid attachmentId) : FileStreamResult(content, ServedType(contentType))
{
    // Chrome and Firefox play an H.264 MOV as the MP4 container, but a declared video/quicktime can stop it, so it is served as MP4
    // (still an attachment under its .mov name). The stored type is unchanged.
    private const string QuickTimeType = "video/quicktime";

    private const string Mp4Type = "video/mp4";

    // An SVG may load nothing from elsewhere whatever the sanitiser missed (only its own styles and data: images).
    private const string SvgPolicy = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:";

    private static string ServedType(string stored)
        => stored.Split(';')[0].Trim().Equals(QuickTimeType, StringComparison.OrdinalIgnoreCase) ? Mp4Type : stored;

    public override Task ExecuteResultAsync(ActionContext context)
    {
        // A video seeks by ranged requests; its bytes never change under one attachment id, so the id is the tag. Other files are unchanged.
        if (AttachmentServing.IsPlayable(ContentType))
        {
            EnableRangeProcessing = true;
            EntityTag = new EntityTagHeaderValue($"\"{attachmentId:N}\"");
        }

        var headers = context.HttpContext.Response.Headers;
        if (inline)
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(name);
            headers.ContentDisposition = disposition.ToString();
        }
        else
        {
            FileDownloadName = name;
        }

        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = ContentType.StartsWith("image/svg+xml", StringComparison.OrdinalIgnoreCase) ? SvgPolicy : "sandbox";
        return base.ExecuteResultAsync(context);
    }
}
