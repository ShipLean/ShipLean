using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Logging;
using ShipLean.WebApi.Features.Findings.Collector;
using ShipLean.WebApi.Tests.Auth;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// Every answer a page on another site gets, and the ceiling on the body.
[TestFixture]
public class CollectorTests : ApiFixture
{
    private readonly AnsweringIntake _intake = new();
    private readonly RecordedLogs _logs = new();

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(_intake));
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(_logs));
    };

    // A batch of exactly that many bytes, padded with a field no one reads.
    private static string BatchOf(string app, int bytes)
    {
        var start = $$"""{"app":"{{app}}","pad":" """.TrimEnd();
        return start + new string('x', bytes - start.Length - 2) + "\"}";
    }

    [TestCase("")]
    [TestCase("/")]
    public async Task Collector_WhenAnotherSitePostsPlainText_ShouldAnswer204WithTheCorsHeader(string slash)
    {
        using var request = CollectorRequests.Post();
        request.RequestUri = new Uri(FindingsCollectorPipeline.Path.ToUpperInvariant() + slash, UriKind.Relative);

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
    }

    [TestCase("not json")]
    [TestCase("""{"app":"Notes App","sent":1e400}""")]
    [TestCase("""{"app":"\ud800"}""")]
    [TestCase("""{"app":"Notes App","events":[{"tags":{"\ud800":1}}]}""")]
    [TestCase("""{"app":"Notes App","events":[{"tags":{"a":[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]}}]}""")]
    public async Task Collector_WhenTheBodyIsNotABatch_ShouldAnswer400WithTheCorsHeader(string body)
    {
        using var request = CollectorRequests.Post(body);

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
    }

    [Test]
    public async Task Collector_WhenTheBodyIsNotUtf8_ShouldAnswer400WithTheCorsHeader()
    {
        using var content = new ByteArrayContent([.. "{\"app\":\""u8, 0xC3, 0x28, .. "\"}"u8]);

        using var response = await Client.PostAsync(FindingsCollectorPipeline.Path, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
    }

    [Test]
    public async Task Collector_WhenTheAppIsUnknown_ShouldAnswer404WithTheCorsHeader()
    {
        using var request = CollectorRequests.Post($$"""{"app":"{{nameof(FindingsIntakeResult.UnknownApp)}}"}""");

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Collector_WhenTheBodyIsOver64KbWithoutALength_ShouldAnswer413(bool chunked)
    {
        var app = $"over-{chunked}";
        using var request = CollectorRequests.Post(BatchOf(app, FindingsCollectorPipeline.LargestBody + 1));
        request.Headers.TransferEncodingChunked = chunked;

        using var response = await Client.SendAsync(request);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.RequestEntityTooLarge)).Error.ShouldBe("The body is over 65,536 bytes.");
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
        _intake.Batches.ShouldNotContain(batch => batch.App == app);
        // A refused size is the sender's doing: no error is logged for it. Only 500s and the like should page anyone.
        _logs.Events.Where(line => line.Contains(nameof(BadHttpRequestException), StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Collector_WhenTheBodyIsExactly64Kb_ShouldTakeIt(bool chunked)
    {
        var app = $"full-{chunked}";
        using var request = CollectorRequests.Post(BatchOf(app, FindingsCollectorPipeline.LargestBody));
        request.Headers.TransferEncodingChunked = chunked;

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _intake.Batches.ShouldContain(batch => batch.App == app);
    }

    [TestCase("GET")]
    [TestCase("OPTIONS")]
    public async Task Collector_WhenGetOrOptions_ShouldAnswer405WithTheCorsHeader(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), FindingsCollectorPipeline.Path);

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe([HttpMethod.Post.Method]);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
    }

    [Test]
    public async Task Collector_WhenThePathOnlyStartsTheSame_ShouldLeaveItAlone()
    {
        // A client that follows no redirect: signed out, this path is answered with one.
        using var client = AuthClient.Create(Host, sendClientHeader: false);
        using var content = new StringContent(CollectorRequests.Batch, Encoding.UTF8, "text/plain");

        using var response = await client.PostAsync(FindingsCollectorPipeline.Path + "/more", content);

        CollectorRequests.AllowedOrigin(response).ShouldBeNull();
    }
}
