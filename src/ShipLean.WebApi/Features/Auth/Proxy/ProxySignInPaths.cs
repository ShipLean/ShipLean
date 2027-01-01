using ShipLean.WebApi.Features.Findings.Collector;
using ShipLean.WebApi.Features.WorkItemDetails.Attachments;

namespace ShipLean.WebApi.Features.Auth.Proxy;

// Where proxy identity is never read, even in proxy mode: /mcp, the agents' upload and download URLs and the machine OAuth endpoints keep their own scheme (an
// agent's bearer), so a proxy token header named Authorization can't be mistaken for one. Nor on the Findings collector,
// which other apps send to with no sign-in. The proxy is told to skip them.
public static class ProxySignInPaths
{
    public static IReadOnlyList<PathString> Skipped { get; } = ["/mcp", "/linear/graphql", "/oauth/token", "/oauth/register", "/oauth/revoke", UploadServices.Path, DownloadServices.Path, FindingsCollectorPipeline.Path];

    public static bool IsSkipped(PathString path) => Skipped.Any(path.StartsWithSegments);
}
