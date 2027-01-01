using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Logging;

namespace ShipLean.WebApi.Tests.Findings.Collector;

[TestFixture]
public class CollectorFailureTests : ApiFixture
{
    private readonly RecordedLogs _logs = new();

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new ThrowingIntake()));
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(_logs));
    };

    [Test]
    public async Task Collector_WhenTheIntakeThrows_ShouldAnswer500WithTheCorsHeader()
    {
        using var request = CollectorRequests.Post("""{"app":"private-words"}""");

        using var response = await Client.SendAsync(request);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.InternalServerError)).Code.ShouldBe(ApiErrorCodes.Internal);
        CollectorRequests.AllowedOrigin(response).ShouldBe("*");
        _logs.Events.ShouldContain(line => line.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.Events.ShouldNotContain(line => line.Contains("private-words", StringComparison.Ordinal));
    }
}
