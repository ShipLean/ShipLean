using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.DemoAssets;

internal static class DemoAssetLinkHost
{
    // The link is on the host the request came in on. A cluster service name cannot be opened from a laptop, so no link is made.
    public static void RequireOpenable(string baseUrl)
    {
        if (RequestOrigin.HostIsClusterService(baseUrl))
        {
            throw ApiException.Validation(
                "There is no link: the only host available is a cluster service name, which a laptop cannot open. Ask an admin to set base_url to the public origin.");
        }
    }

    public static string KindWire(DemoAssetKind kind) => kind.ToString().ToLowerInvariant();
}
