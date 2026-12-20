using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch.Cursor;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.AgentSession;

// A session token is for /mcp only: /api accepts only a device-session bearer, whatever else the request carries.
[TestFixture]
public class SessionTokenCannotReachApiTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [TestCase("api/projects")]
    [TestCase("api/work-items")]
    public async Task Api_WhenCalledWithALiveSessionToken_ShouldAnswer401(string path)
    {
        await using var database = await OpenDatabaseAsync();
        var cursor = await CursorDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), Host.Services);
        var token = await Host.Services.GetRequiredService<IAgentSessionTokens>().IssueAsync(cursor.SessionId);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add(TestAuthentication.UserHeader, TestAuthentication.AnonymousValue);

        using var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
