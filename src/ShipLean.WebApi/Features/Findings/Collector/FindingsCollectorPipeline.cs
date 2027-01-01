namespace ShipLean.WebApi.Features.Findings.Collector;

// Runs ahead of everything that can answer /v1/findings. It always calls the next middleware, never ends a branch, so
// the request still meets the rate limiter and the controller.
public static class FindingsCollectorPipeline
{
    // TODO: only passes the request on; replace with, for /v1/findings, the CORS header on every answer and a 500 for an
    // exception (K2).
    public static IApplicationBuilder UseFindingsCollector(this IApplicationBuilder app)
        => app.Use((context, next) => next(context));
}
