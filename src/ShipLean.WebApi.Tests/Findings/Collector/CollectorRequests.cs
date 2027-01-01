using System.Net;
using System.Text;
using ShipLean.WebApi.Features.Findings.Collector;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// POST /v1/findings as the libraries send it. A double stands behind IFindingsIntake, so the app name picks the answer.
internal static class CollectorRequests
{
    public const string Batch = """{"app":"Notes App"}""";

    public static HttpRequestMessage Post(string body = Batch, string? forwardedFor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, FindingsCollectorPipeline.Path)
        {
            Content = new StringContent(body, Encoding.UTF8, "text/plain"),
        };
        request.Headers.Add("Origin", "https://notes.example.com");
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        return request;
    }

    public static async Task<HttpStatusCode> StatusAsync(HttpClient client, HttpRequestMessage request)
    {
        using (request)
        {
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }
    }

    public static string? AllowedOrigin(HttpResponseMessage response)
        => response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? string.Join(',', values) : null;
}
