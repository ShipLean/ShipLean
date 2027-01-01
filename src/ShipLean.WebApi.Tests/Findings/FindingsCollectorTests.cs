using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Findings;

// POST /v1/findings as a browser on another site calls it: signed out, the batch as text/plain.
[TestFixture]
public class FindingsCollectorTests : ApiFixture
{
    private const string Url = "/v1/findings";

    protected override TestUser SignedInAs => TestUser.Anonymous;

    private static StringContent Text(string body) => new(body, Encoding.UTF8, "text/plain");

    [TestCase("batch-js.json")]
    [TestCase("batch-mcp.json")]
    public async Task FindingsCollector_WhenSignedOut_ShouldAnswer204WithoutABody(string file)
    {
        var batch = await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", file));

        using var response = await Client.PostAsync(Url, Text(batch));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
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
