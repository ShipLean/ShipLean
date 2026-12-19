using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ShipLean.WebApi.Features.DesignReview;

// A design's file, shown in place and never as an attachment: an .html or .htm name is text/html, anything else keeps its stored type. A text/html
// response gets the review script (DesignFrameInjection); every other file is the bytes as uploaded. The review headers are the anti-framing
// filter's, so they also reach the errors.
internal sealed class DesignFrameResult(Stream content, string contentType, string name) : IActionResult
{
    private const string HtmlType = "text/html; charset=utf-8";

    private static string ServedType(string stored, string name)
        => name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) ? HtmlType : stored;

    private static bool IsHtml(string type) => type.StartsWith("text/html", StringComparison.OrdinalIgnoreCase);

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        var served = ServedType(contentType, name);
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(name);
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, max-age=300";
        response.ContentType = served;
        var cancellationToken = context.HttpContext.RequestAborted;
        await using (content)
        {
            if (!IsHtml(served))
            {
                await content.CopyToAsync(response.Body, cancellationToken);
                return;
            }

            using var page = new MemoryStream();
            await content.CopyToAsync(page, cancellationToken);
            var injected = DesignFrameInjection.Inject(page.ToArray(), DesignReviewScript.Tag());
            response.ContentLength = injected.Length;
            await response.Body.WriteAsync(injected, cancellationToken);
        }
    }
}
