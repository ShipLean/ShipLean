using System.Net;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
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
        services.AddSingleton<IStartupFilter, LeavingSender>();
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

    [Test]
    public async Task Collector_WhenTheDatabaseRefuses_ShouldLogItsTypeAndSqlStateAlone()
    {
        var app = ThrowingIntake.Refused + "private-words";

        var status = await CollectorRequests.StatusAsync(Client, CollectorRequests.Post($$"""{"app":"{{app}}"}"""));

        status.ShouldBe(HttpStatusCode.InternalServerError);
        _logs.Events.ShouldContain(line => line.Contains(nameof(PostgresException), StringComparison.Ordinal)
            && line.Contains(PostgresErrorCodes.DiskFull, StringComparison.Ordinal));
        _logs.Events.Where(line => line.Contains(app, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public async Task Collector_WhenTheSenderLeavesMidBody_ShouldLogNoError()
    {
        // The same exception from the database is an error, which also shows that these logs would see one.
        var dropped = await CollectorRequests.StatusAsync(Client, CollectorRequests.Post($$"""{"app":"{{ThrowingIntake.Dropped}}"}"""));
        var errorsBefore = Errors();
        using var leaving = CollectorRequests.Post();
        leaving.Headers.Add(LeavingSender.Header, "yes");

        using var response = await Client.SendAsync(leaving);

        dropped.ShouldBe(HttpStatusCode.InternalServerError);
        errorsBefore.ShouldContain(line => line.Contains(nameof(ConnectionResetException), StringComparison.Ordinal));
        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Error.ShouldBe("The body did not arrive.");
        Errors().ShouldBe(errorsBefore);

        IReadOnlyList<string> Errors() => [.. _logs.Events.Where(line => line.StartsWith("Error", StringComparison.Ordinal))];
    }
}
