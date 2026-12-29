using System.Net;
using ShipLean.Application.Features.TaskChanges.Hosts;

namespace ShipLean.UnitTest.TaskChanges.Hosts;

[TestFixture]
public class CodeHostReplyTests
{
    // HttpClient's own timeout stops at the headers. Without a limit on the body too, one stalled reply stops the design read loop for good.
    [Test]
    public async Task GetAsync_WhenTheBodyStallsAfterTheHeaders_ShouldEndAtTheClientTimeoutAsAFailedCall()
    {
        using var client = new HttpClient(new StalledBodyHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };

        var reply = await WithinTenSecondsAsync(CodeHostReply.GetAsync(client, new Uri("https://code.example.com/tree"), _ => { }, CancellationToken.None));

        reply.Status.ShouldBe(0);
        reply.Body.ShouldBeNull();
    }

    [Test]
    public async Task GetAsync_WhenTheCallerCancelsDuringTheBody_ShouldThrow()
    {
        using var client = new HttpClient(new StalledBodyHandler()) { Timeout = TimeSpan.FromSeconds(30) };
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Should.ThrowAsync<OperationCanceledException>(
            () => WithinTenSecondsAsync(CodeHostReply.GetAsync(client, new Uri("https://code.example.com/tree"), _ => { }, caller.Token)));
    }

    // A call that never ends fails the test instead of hanging the run.
    private static async Task<CodeHostReply> WithinTenSecondsAsync(Task<CodeHostReply> call)
    {
        (await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10)))).ShouldBe(call, "the call never ended");
        return await call;
    }

    private sealed class StalledBodyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledStream()) });
    }

    private sealed class StalledStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
    }
}
