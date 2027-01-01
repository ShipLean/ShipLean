using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Findings;

// POST /v1/findings as a browser on another site calls it: signed out, the batch as text/plain. The intake is a double,
// so no answer here depends on which apps exist.
[TestFixture]
public class FindingsCollectorTests : ApiFixture
{
    private const string Url = "/v1/findings";

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new AnsweringIntake()));

    private static StringContent Text(string body) => new(body, Encoding.UTF8, "text/plain");

    private static Task<string> SampleAsync(string file)
        => File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", file));

    // A web batch comes with its page's Origin; the .NET library sends none.
    [TestCase("batch-js.json", "https://notes.example.com")]
    [TestCase("batch-mcp.json", null)]
    public async Task FindingsCollector_WhenSignedOut_ShouldAnswer204WithoutABody(string file, string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = Text(await SampleAsync(file)) };
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
    }

    // MVC would read this content type as a form and leave the action an empty body.
    [Test]
    public async Task FindingsCollector_WhenTheBatchIsSentAsAForm_ShouldReadItAsJson()
    {
        using var content = new StringContent(await SampleAsync("batch-mcp.json"), Encoding.UTF8, "application/x-www-form-urlencoded");

        using var response = await Client.PostAsync(Url, content);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("""{"sent":1.5}""")]
    [TestCase("""{"events":{}}""")]
    public async Task FindingsCollector_WhenTheBodyIsNotABatch_ShouldAnswer400(string body)
    {
        using var response = await Client.PostAsync(Url, Text(body));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }

    [TestCase("GET")]
    [TestCase("HEAD")]
    [TestCase("PUT")]
    [TestCase("DELETE")]
    [TestCase("OPTIONS")]
    public async Task FindingsCollector_WhenGet_ShouldAnswer405(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), Url);

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe([HttpMethods.Post]);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }
}
