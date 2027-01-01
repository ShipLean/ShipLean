using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Findings.Collector;

// The front door of /v1/findings (K2), ahead of everything that can answer it: anyone may send, from any website, so every
// answer carries the CORS header, nobody's ShipLean session is looked at, and no more than a little is ever read.
public static class FindingsCollectorPipeline
{
    public const string Path = "/v1/findings";
    public const int LargestBody = 65_536;

    // Kestrel counts a chunked body's framing too, so its ceiling is higher and the controller counts the body itself.
    private const int LargestOnTheWire = 2 * LargestBody;

    public static IApplicationBuilder UseFindingsCollector(this IApplicationBuilder app)
    {
        var logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("ShipLean.Findings.Collector");
        return app.Use(async (context, next) =>
        {
            var request = context.Request;
            var response = context.Response;
            if (!IsCollector(request.Path))
            {
                await next(context);
                return;
            }

            // On starting, not set here: whoever writes an error clears the headers first.
            response.OnStarting(() =>
            {
                response.Headers.AccessControlAllowOrigin = "*";
                return Task.CompletedTask;
            });

            // Kestrel holds this for a body without a length too, and for one nobody reads (a 429, a 405).
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            {
                limit.MaxRequestBodySize = LargestOnTheWire;
            }

            if (!HttpMethods.IsPost(request.Method))
            {
                response.Headers.Allow = HttpMethods.Post;
                response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                return;
            }

            // Before sign-in runs: a visitor's session is never read or renewed here.
            request.Headers.Remove(HeaderNames.Cookie);
            request.Headers.Remove(HeaderNames.Authorization);
            try
            {
                await next(context);
            }
            catch (Exception) when (context.RequestAborted.IsCancellationRequested)
            {
                // The sender left: there is nobody to answer and nothing to report.
            }
            catch (BadHttpRequestException e) when (!response.HasStarted)
            {
                // A body that is too large, too slow or cut short. The sender's doing, so not logged. No token: the sender may
                // be gone by now, and without one the writer lets that pass.
                await ApiErrorWriter.WriteAsync(response, e, CancellationToken.None);
            }
            catch (Exception e) when (e is not ApiException && !response.HasStarted)
            {
                LogFailure(logger, e);
                await ApiErrorWriter.WriteAsync(response, ApiException.Internal(), context.RequestAborted);
            }
        });
    }

    // The type, and PostgreSQL's five-character code when it has one. Nothing else of the exception: its message and detail
    // can quote what was sent (K3).
    private static void LogFailure(ILogger logger, Exception exception)
        => logger.LogError(
            "The findings collector failed with {ExceptionType} {SqlState}",
            exception.GetType().FullName,
            (exception as PostgresException)?.SqlState);

    // As routing sees it: any case, with or without a closing slash.
    private static bool IsCollector(PathString path)
        => path.StartsWithSegments(Path, out var rest) && rest.Value is "" or "/";
}
