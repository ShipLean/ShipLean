using Microsoft.Extensions.Configuration;
using ShipLean.Application.Integrations;

namespace ShipLean.Application.Features.Meetings;

// SHIPLEAN_SCRIBEWORKS_URL: the ScribeWorks server a scribeworks meeting's recording opens on (<url>/recordings/<id>). ScribeWorks
// is self-hosted, so there is no default: unset, a scribeworks meeting has no link. A value that is not an absolute http or https
// address throws, naming the setting.
public static class ScribeWorksEnv
{
    public const string UrlKey = "SHIPLEAN_SCRIBEWORKS_URL";

    // Called with the configuration of the moment, never a copy taken while services were being added.
    public static Uri? Read(IConfiguration configuration)
    {
        var value = IntegrationEnv.Read(configuration, UrlKey);
        if (value is null)
        {
            return null;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{UrlKey} must be an absolute http or https address, such as https://scribeworks.example.com.");
        }

        return url;
    }
}
