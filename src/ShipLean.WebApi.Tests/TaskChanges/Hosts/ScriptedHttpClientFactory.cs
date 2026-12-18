namespace ShipLean.WebApi.Tests.TaskChanges.Hosts;

// An IHttpClientFactory whose clients answer from a function, for replies that need headers (a next page). Every request is kept.
public sealed class ScriptedHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> answer) : IHttpClientFactory
{
    private readonly List<Uri> _requests = [];

    public IReadOnlyList<Uri> Requests => _requests;

    public HttpClient CreateClient(string name) => new(new Scripted(answer, _requests));

    private sealed class Scripted(Func<HttpRequestMessage, HttpResponseMessage> answer, List<Uri> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Add(request.RequestUri!);
            return Task.FromResult(answer(request));
        }
    }
}
