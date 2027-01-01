using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Contracts.Auth;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Findings.Collector;
using ShipLean.WebApi.Tests.Auth;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// A visitor who is also signed in to ShipLean. Past half its 14 days the cookie is renewed by whoever reads it, which is
// how this sees that the collector didn't. The clock starts at the real time, as in SessionTests.
[TestFixture]
public class CollectorSessionTests : ApiFixture
{
    private readonly FakeTimeProvider _clock = new(TimeProvider.System.GetUtcNow());

    protected override bool UseTestSignIn => false;

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<TimeProvider>(_clock);
        services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new AnsweringIntake()));
    };

    [Test]
    public async Task Collector_WhenASessionCookieIsSent_ShouldNotRenewIt()
    {
        var user = new AppUserBuilder();
        await using (var db = await OpenDatabaseAsync())
        {
            await user.InsertAsync(db);
        }

        using var signIn = AuthClient.Create(Host);
        using var signedIn = await signIn.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, AppUserBuilder.ArrangedPassword));
        var cookie = signedIn.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        _clock.Advance(TimeSpan.FromDays(8));
        using var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = new Uri(Host.BaseUrl) };

        using var post = CollectorRequests.Post();
        post.Headers.Add("Cookie", cookie);
        using var collected = await client.SendAsync(post);
        using var read = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        read.Headers.Add("Cookie", cookie);
        using var me = await client.SendAsync(read);

        collected.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        collected.Headers.Contains("Set-Cookie").ShouldBeFalse();
        me.Headers.Contains("Set-Cookie").ShouldBeTrue();
    }
}
