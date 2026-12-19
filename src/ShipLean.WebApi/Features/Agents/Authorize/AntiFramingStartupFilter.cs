namespace ShipLean.WebApi.Features.Agents.Authorize;

// X-Frame-Options: DENY and CSP frame-ancestors 'none' on every response, so a sibling site cannot frame the consent page
// (RFC 6749 10.13, RFC 9700). Under /api/mockups/ it sets the mock-up sandbox headers instead, and under /api/design-frames/ the review frame's, errors included. First in the pipeline and set as the response starts, so it also covers static files, the
// SPA shell and error bodies. A CSP header set elsewhere keeps its directives and gets this one appended.
public sealed class AntiFramingStartupFilter : IStartupFilter
{
    public const string FrameOptions = "X-Frame-Options";
    public const string ContentSecurityPolicy = "Content-Security-Policy";
    public const string FrameAncestorsNone = "frame-ancestors 'none'";

    // A mock-up page runs scripts in a sandboxed frame of the app, so everything under this prefix is framable by this origin only.
    public const string MockupPathPrefix = "/api/mockups";
    public const string MockupPolicy = "sandbox allow-scripts; frame-ancestors 'self'";
    // A design under review is the same, with forms allowed (but posting nowhere) so its choice forms reach the page's script (D20).
    public const string DesignFramePathPrefix = "/api/design-frames";
    public const string DesignFramePolicy = "sandbox allow-scripts allow-forms; form-action 'none'; frame-ancestors 'self'";
    public const string ReferrerPolicy = "Referrer-Policy";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                var mockup = context.Request.Path.StartsWithSegments(MockupPathPrefix);
                if (mockup || context.Request.Path.StartsWithSegments(DesignFramePathPrefix))
                {
                    headers.Remove(FrameOptions);
                    headers[ContentSecurityPolicy] = mockup ? MockupPolicy : DesignFramePolicy;
                    headers.XContentTypeOptions = "nosniff";
                    headers[ReferrerPolicy] = "no-referrer";
                    return Task.CompletedTask;
                }

                headers[FrameOptions] = "DENY";
                var existing = headers[ContentSecurityPolicy].ToString();
                if (!existing.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase))
                {
                    headers[ContentSecurityPolicy] = existing.Length == 0 ? FrameAncestorsNone : $"{existing}; {FrameAncestorsNone}";
                }
                return Task.CompletedTask;
            });
            return nextMiddleware();
        });
        next(app);
    };
}
