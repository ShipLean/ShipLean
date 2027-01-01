using System.Net;
using System.Text;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Features.Findings.Collector;

namespace ShipLean.WebApi.Tests.Findings.Collector;

[TestFixture]
public class CollectorProxySignInTests : ProxyApiFixture
{
    protected override Action<IServiceCollection>? ConfigureProxyTestServices
        => services => services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new AnsweringIntake()));

    [Test]
    public async Task Collector_WhenProxySignInIsOnAndAnIdentityIsSent_ShouldNotSignIn()
    {
        var email = $"proxy-{Guid.NewGuid():N}@shiplean.test";
        using var client = ProxyClient().WithIdentity(email, "Ada Lovelace");
        using var content = new StringContent(CollectorRequests.Batch, Encoding.UTF8, "text/plain");

        using var response = await client.Http.PostAsync(FindingsCollectorPipeline.Path, content);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
        await using var db = await OpenDatabaseAsync();
        (await db.QuerySingleAsync<int>("SELECT count(*)::int FROM app_user WHERE lower(email) = lower(@email)", new { email })).ShouldBe(0);
    }
}
