using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Findings;

// What the controller hands to IFindingsIntake and how it answers what comes back (K2). The intake here answers by app name.
[TestFixture]
public class FindingsCollectorIntakeTests : ApiFixture
{
    private readonly AnsweringIntake _intake = new();

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(_intake));

    private async Task<HttpResponseMessage> SendAsync(string app)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/findings")
        {
            Content = new StringContent($$"""{"app":"{{app}}"}""", Encoding.UTF8, "text/plain"),
        };
        request.Headers.Add("Origin", "https://notes.example.com");
        request.Headers.Add("User-Agent", "ExampleApp/1.0");
        request.Headers.Add("Accept-Language", "en-AU");
        return await Client.SendAsync(request);
    }

    [Test]
    public async Task FindingsCollector_WhenABatchArrives_ShouldGiveTheIntakeItAndTheSendersHeaders()
    {
        using var response = await SendAsync("Notes App");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _intake.Batches.ShouldContain(batch => batch.App == "Notes App");
        _intake.Senders.ShouldContain(new FindingsSender("https://notes.example.com", "ExampleApp/1.0", "en-AU"));
    }

    [TestCase(nameof(FindingsIntakeResult.UnknownApp), HttpStatusCode.NotFound, ApiErrorCodes.NotFound)]
    [TestCase(nameof(FindingsIntakeResult.TooMany), HttpStatusCode.TooManyRequests, ApiErrorCodes.RateLimited)]
    public async Task FindingsCollector_WhenTheIntakeRefuses_ShouldAnswerItsStatus(string app, HttpStatusCode status, string code)
    {
        using var response = await SendAsync(app);

        (await ApiClient.ReadApiErrorAsync(response, status)).Code.ShouldBe(code);
    }

    private sealed class AnsweringIntake : IFindingsIntake
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<(FindingsBatchDto Batch, FindingsSender Sender)> _received = new();

        public IReadOnlyCollection<FindingsBatchDto> Batches => [.. _received.Select(r => r.Batch)];

        public IReadOnlyCollection<FindingsSender> Senders => [.. _received.Select(r => r.Sender)];

        public Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
        {
            _received.Enqueue((batch, sender));
            return Task.FromResult(Enum.TryParse<FindingsIntakeResult>(batch.App, out var result) ? result : FindingsIntakeResult.Stored);
        }
    }
}
