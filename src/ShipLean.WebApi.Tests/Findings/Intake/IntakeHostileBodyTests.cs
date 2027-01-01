using System.Net;
using System.Text;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Findings.Intake;

// Bodies only a hostile or broken sender writes, through the endpoint and the real intake: each is a 400, never a 500.
[TestFixture]
public class IntakeHostileBodyTests : IntakeFixture
{
    private string _app = null!;

    protected override TestUser SignedInAs => TestUser.Anonymous;

    [OneTimeSetUp]
    public async Task ArrangeProjectAsync() => (_, _app) = await ArrangeAsync();

    // The body is sent byte for byte: %APP% is the project's app name, and a char up to U+00FF is one byte.
    private async Task<HttpStatusCode> SendAsync(string body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/findings")
        {
            Content = new ByteArrayContent(Encoding.Latin1.GetBytes(body.Replace("%APP%", _app, StringComparison.Ordinal))),
        };
        request.Headers.Add("Origin", Origin);
        using var response = await Client.SendAsync(request);
        return response.StatusCode;
    }

    private static string Web(string app = "%APP%", string name = "a", string rest = "", string batch = "")
        => $$"""{"app":"{{app}}","library":"js/0.1.0","sent":1{{batch}},"events":[{"name":"{{name}}","at":1{{rest}}}]}""";

    private static string Mcp(string rest)
        => $$"""{"app":"%APP%","library":"mcp-dotnet/0.1.0","sent":1,"events":[{"name":"a","at":1,"installation":"h"{{rest}}}]}""";

    private static IEnumerable<TestCaseData> Bodies()
    {
        static TestCaseData Body(string name, string body) => new TestCaseData(body).SetArgDisplayNames(name);

        yield return Body("number 1e999", Web(rest: ""","number":1e999"""));
        yield return Body("number NaN", Web(rest: ""","number":"NaN" """));
        yield return Body("null tag", Web(rest: ""","tags":{"k":null}"""));
        yield return Body("object tag", Web(rest: ""","tags":{"k":{"a":1}}"""));
        yield return Body("array tag", Web(rest: ""","tags":{"k":[1]}"""));
        yield return Body("lone surrogate in a tag", Web(rest: ""","tags":{"k":"\ud800"}"""));
        yield return Body("lone surrogate in a tag key", Web(rest: ""","tags":{"\ud800":1}"""));
        yield return Body("U+0000 in a tag", Web(rest: ""","tags":{"k":"\u0000"}"""));
        yield return Body("U+0000 in a tag key", Web(rest: ""","tags":{"\u0000":1}"""));
        yield return Body("broken bytes in a tag", Web(rest: ",\"tags\":{\"k\":\"\u00ff\"}"));
        yield return Body("broken bytes in a tag key", Web(rest: ",\"tags\":{\"\u00ff\":1}"));
        yield return Body("broken bytes in app", Web(app: "\u00ff"));
        yield return Body("lone surrogate in app", Web(app: """\ud800"""));
        yield return Body("U+0000 in app", Web(app: """\u0000"""));
        yield return Body("lone surrogate in name", Web(name: """\ud800"""));
        yield return Body("lone surrogate in person", Web(batch: ""","person":"\ud800" """));
        yield return Body("U+0000 in person", Web(batch: ""","person":"\u0000" """));
        yield return Body("U+0000 in installation", """{"app":"%APP%","library":"mcp-x","sent":1,"events":[{"name":"a","at":1,"installation":"\u0000"}]}""");
        yield return Body("lone surrogate in clientInfo", Mcp(""","agent":{"clientInfo":"\ud800"}"""));
        yield return Body("U+0000 in userAgent", Mcp(""","agent":{"userAgent":"\u0000"}"""));
    }

    [Test]
    public async Task Intake_WhenTheEndpointHandsOnAGoodBody_ShouldStoreIt()
    {
        var status = await SendAsync(Web(rest: ""","number":1,"tags":{"k":"v"}"""));

        status.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCaseSource(nameof(Bodies))]
    public async Task Intake_WhenTheEndpointHandsOnAHostileBody_ShouldAnswer400(string body)
    {
        var status = await SendAsync(body);

        status.ShouldBe(HttpStatusCode.BadRequest);
    }
}
