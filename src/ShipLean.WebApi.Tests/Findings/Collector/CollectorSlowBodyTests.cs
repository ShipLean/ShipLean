using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Findings.Collector;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// A sender that starts a body and never finishes it. Written on a socket: HttpClient reads no answer while it still sends.
[TestFixture]
public class CollectorSlowBodyTests : ApiFixture
{
    private readonly SignallingClock _clock = new();

    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<TimeProvider>(_clock);
        services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new AnsweringIntake()));
    };

    [Test]
    public async Task Collector_WhenTheBodyStopsArriving_ShouldGiveUpWithTheCorsHeader()
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var host = new Uri(Host.BaseUrl);
        var reading = _clock.ExpectTimer(FindingsCollectorController.BodyPatience, bound.Token);
        using var socket = new TcpClient();
        await socket.ConnectAsync(host.Host, host.Port, bound.Token);
        await using var stream = socket.GetStream();
        var head = $"POST {FindingsCollectorPipeline.Path} HTTP/1.1\r\nHost: {host.Authority}\r\nContent-Type: text/plain\r\nContent-Length: 100\r\nConnection: close\r\n\r\n{{\"app\":";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), bound.Token);
        await reading;

        _clock.Advance(FindingsCollectorController.BodyPatience);
        using var reader = new StreamReader(stream, Encoding.ASCII);
        var answer = new List<string>();
        while (await reader.ReadLineAsync(bound.Token) is { Length: > 0 } line)
        {
            answer.Add(line);
        }

        answer[0].ShouldStartWith("HTTP/1.1 408");
        answer.ShouldContain("Access-Control-Allow-Origin: *");
    }
}
