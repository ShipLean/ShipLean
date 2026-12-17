using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ShipLean.WebApi.Features.Design;

// A page's file, shown in place: an .html or .htm name is text/html, anything else keeps its stored type. Never an attachment.
// The sandbox headers are the anti-framing filter's, so they also reach the errors.
internal sealed class MockupFileResult(Stream content, string contentType, string name) : FileStreamResult(content, ServedType(contentType, name))
{
    private const string HtmlType = "text/html; charset=utf-8";

    private static string ServedType(string stored, string name)
        => name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) ? HtmlType : stored;

    public override Task ExecuteResultAsync(ActionContext context)
    {
        var headers = context.HttpContext.Response.Headers;
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(name);
        headers.ContentDisposition = disposition.ToString();
        headers.CacheControl = "private, max-age=300";
        return base.ExecuteResultAsync(context);
    }
}
