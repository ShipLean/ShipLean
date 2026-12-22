using System.Net;
using System.Text;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

[TestFixture]
public class FakeCursorServerTests
{
    [Test]
    public async Task Server_WhenStartedOnPortZero_ShouldRecordARequestAndAnswerTheCannedBody()
    {
        await using var server = await FakeCursorServer.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(server.Url) };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/agents/bc-1/archive") { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new("Bearer", "tok");

        using var response = await http.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        new Uri(server.Url).Port.ShouldBeGreaterThan(0);
        var seen = server.Received.Single();
        seen.Route.ShouldBe(CursorWire.Archive);
        seen.Path.ShouldBe("/v1/agents/bc-1/archive");
        seen.Bearer.ShouldBe("tok");
        seen.Body.ShouldBe("{}");
    }

    [Test]
    public async Task Answer_WhenARouteIsScripted_ShouldReplyWithItsStatusAndBody()
    {
        await using var server = await FakeCursorServer.StartAsync();
        server.Answer(CursorWire.GetRun, 503, "down");
        using var http = new HttpClient { BaseAddress = new Uri(server.Url) };

        using var response = await http.GetAsync("/v1/agents/bc-1/runs/run-1");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).ShouldBe("down");
        server.Received.Single().Route.ShouldBe(CursorWire.GetRun);
    }
}
