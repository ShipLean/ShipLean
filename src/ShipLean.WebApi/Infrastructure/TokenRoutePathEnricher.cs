using Serilog.Core;
using Serilog.Events;

namespace ShipLean.WebApi.Infrastructure;

// Keeps URL tokens out of the logs. The hosting log scope carries the raw RequestPath, and Serilog copies scope
// properties onto every event logged during the request (console, Seq, OTLP). On a route whose pattern has a
// {token} parameter (api/uploads/{token}, api/uploads/payloads/{token}, api/downloads/{token}) that path is the
// credential, so this swaps it for the route pattern. Every other request keeps its RequestPath.
// Added after Enrich.FromLogContext() in Program.cs: the scope property is already on the event (scopes are added
// only if absent, so the provider's own pass afterwards leaves this value alone). currentEndpoint reads the request's
// matched endpoint (ICurrentRequest.Endpoint in Program.cs). A Func, because Serilog builds its enrichers before a request exists.
public sealed class TokenRoutePathEnricher(Func<Endpoint?> currentEndpoint) : ILogEventEnricher
{
    public const string PropertyName = "RequestPath";
    public const string TokenParameter = "token";
    public const string MockupPathPrefix = "/api/mockups/";
    public const string MockupRedacted = "/api/mockups/{token}";
    public const string DesignFramePathPrefix = "/api/design-frames/";
    public const string DesignFrameRedacted = "/api/design-frames/{token}";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        // The mock-up route's token is in the path of an unmatched request too (/api/mockups/<token>/a/b falls to the catch-all).
        if (logEvent.Properties.TryGetValue(PropertyName, out var logged)
            && logged is ScalarValue { Value: string path }
            && path.StartsWith(MockupPathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty(PropertyName, new ScalarValue(MockupRedacted)));
            return;
        }

        if (logged is ScalarValue { Value: string designPath }
            && designPath.StartsWith(DesignFramePathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty(PropertyName, new ScalarValue(DesignFrameRedacted)));
            return;
        }

        if (currentEndpoint() is not RouteEndpoint { RoutePattern: var pattern }
            || pattern.GetParameter(TokenParameter) is null)
        {
            return;
        }

        logEvent.AddOrUpdateProperty(new LogEventProperty(PropertyName, new ScalarValue(pattern.RawText ?? "(token route)")));
    }
}
