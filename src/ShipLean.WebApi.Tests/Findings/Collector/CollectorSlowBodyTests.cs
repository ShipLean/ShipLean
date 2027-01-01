using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Findings.Collector;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// A sender whose body never finishes, or is declared far too long. Written on a socket: HttpClient reads no answer while
// it still sends.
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

    // The head of a POST that declares this many bytes and sends the first few.
    private async Task<TcpClient> StartSendingAsync(int declared, CancellationToken cancellationToken)
    {
        var host = new Uri(Host.BaseUrl);
        var socket = new TcpClient();
        await socket.ConnectAsync(host.Host, host.Port, cancellationToken);
        var head = $"POST {FindingsCollectorPipeline.Path} HTTP/1.1\r\nHost: {host.Authority}\r\nContent-Type: text/plain\r\nContent-Length: {declared}\r\nConnection: close\r\n\r\n{{\"app\":";
        await socket.GetStream().WriteAsync(Encoding.ASCII.GetBytes(head), cancellationToken);
        return socket;
    }

    private static async Task<string> AnswerAsync(TcpClient socket, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(socket.GetStream(), Encoding.ASCII);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    [Test]
    public async Task Collector_WhenTheBodyStopsArriving_ShouldGiveUpWithTheCorsHeader()
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var reading = _clock.ExpectTimer(FindingsCollectorController.BodyPatience, bound.Token);
        using var socket = await StartSendingAsync(100, bound.Token);
        await reading;

        _clock.Advance(FindingsCollectorController.BodyPatience);
        var answer = await AnswerAsync(socket, bound.Token);

        answer.ShouldStartWith("HTTP/1.1 408");
        answer.ShouldContain("Access-Control-Allow-Origin: *");
        // Only our limit writes this: Kestrel's minimum rate answers 408 as well.
        answer.ShouldContain("The body took too long to arrive.");
    }

    // The fake clock stands still here, so it is Kestrel's minimum rate, on the real one, that gives up.
    [Test]
    public async Task Collector_WhenKestrelGivesUpOnASlowBody_ShouldAnswerInOurWords()
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var socket = await StartSendingAsync(100, bound.Token);

        var answer = await AnswerAsync(socket, bound.Token);

        answer.ShouldStartWith("HTTP/1.1 408");
        answer.ShouldContain("The body arrived too slowly.");
        answer.ShouldNotContain("MinRequestBodyDataRate");
    }

    [Test]
    public async Task Collector_WhenKestrelRefusesADeclaredLength_ShouldAnswerInOurWords()
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var socket = await StartSendingAsync(1_000_000, bound.Token);

        var answer = await AnswerAsync(socket, bound.Token);

        answer.ShouldStartWith("HTTP/1.1 413");
        answer.ShouldContain("The body is over 65,536 bytes.");
        answer.ShouldNotContain("131072");
    }
}
