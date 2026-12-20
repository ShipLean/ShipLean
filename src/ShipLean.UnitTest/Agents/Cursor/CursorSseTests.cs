using System.Net;
using System.Text;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;
using Shouldly;

namespace ShipLean.UnitTest.Agents.Cursor;

[TestFixture]
public class CursorSseTests
{
    private const string Agent = "bc-1";
    private const string Run = "run-1";

    private static readonly CursorCall Call = new("http://cursor.test", "key");

    [Test]
    public async Task ReadAsync_WhenDataSpansLines_ShouldJoinThemWithANewline()
    {
        var messages = await ReadAllAsync("event: response\ndata: {\"text\":\ndata: \"a\"}\n\n");

        messages.ShouldBe([new SseMessage(null, "response", "{\"text\":\n\"a\"}")]);
    }

    [Test]
    public async Task ReadAsync_WhenCommentsAndBlocksWithoutData_ShouldYieldNoEventForThem()
    {
        var messages = await ReadAllAsync(": ping\n\nevent: thought\n\n: more\nid: 4\nevent: action\ndata: x\n\n");

        messages.ShouldBe([new SseMessage("4", "action", "x")]);
    }

    [Test]
    public async Task ReadAsync_WhenNoEventNameOrSpaceAfterColon_ShouldNameItMessageAndKeepTheValue()
    {
        var messages = await ReadAllAsync("data:no-space\n\n");

        messages.ShouldBe([new SseMessage(null, "message", "no-space")]);
    }

    [Test]
    public async Task ReadAsync_WhenTheStreamEndsMidBlock_ShouldDropTheOpenBlock()
    {
        var messages = await ReadAllAsync("data: whole\n\ndata: cut");

        messages.ShouldBe([new SseMessage(null, "message", "whole")]);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStreamDropsAfterAnId_ShouldReconnectWithLastEventIdAndContinue()
    {
        var handler = new ScriptedHandler(
            _ => Stream200(DroppingStream("id: 7\nevent: thought\ndata: {\"text\":\"one\"}\n\n")),
            _ => Stream200(new MemoryStream(Encoding.UTF8.GetBytes("id: 8\nevent: status\ndata: {\"status\":\"FINISHED\"}\n\n"))));

        var events = await CollectAsync(handler);

        events.ShouldBe([new CursorRunEvent("thought", "one", null), new CursorRunEvent("status", null, "FINISHED")]);
        handler.Requests.Count.ShouldBe(2);
        handler.Requests[0].LastEventId.ShouldBeNull();
        handler.Requests[1].LastEventId.ShouldBe("7");
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStreamKeepsDropping_ShouldThrowATransientRefusalAfterTheBoundedReconnects()
    {
        var handler = new ScriptedHandler(_ => Stream200(DroppingStream(string.Empty)));

        var refused = await Should.ThrowAsync<CursorApiException>(() => CollectAsync(handler));

        refused.Kind.ShouldBe(CursorRefusalKind.Transient);
        handler.Requests.Count.ShouldBe(CursorAgentsHttpApi.MaxReconnects + 1);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStreamEndsWithoutAStatusEvent_ShouldAskForTheRunAndYieldItsStatus()
    {
        var handler = new ScriptedHandler(
            _ => Stream200(new MemoryStream(Encoding.UTF8.GetBytes("event: thought\ndata: {\"text\":\"one\"}\n\n"))),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"CANCELLED\"}") });

        var events = await CollectAsync(handler);

        events.ShouldBe([new CursorRunEvent("thought", "one", null), new CursorRunEvent("status", null, "CANCELLED")]);
        handler.Requests[1].Path.ShouldBe($"/v1/agents/{Agent}/runs/{Run}");
    }

    private static async Task<IReadOnlyList<SseMessage>> ReadAllAsync(string text)
    {
        var messages = new List<SseMessage>();
        await foreach (var message in CursorSse.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(text))))
        {
            messages.Add(message);
        }

        return messages;
    }

    private static async Task<IReadOnlyList<CursorRunEvent>> CollectAsync(ScriptedHandler handler)
    {
        var api = new CursorAgentsHttpApi(new HandlerClients(handler), new CursorRefusals());
        var events = new List<CursorRunEvent>();
        await foreach (var runEvent in api.StreamRunAsync(Call, Agent, Run))
        {
            events.Add(runEvent);
        }

        return events;
    }

    private static HttpResponseMessage Stream200(Stream body)
        => new(HttpStatusCode.OK) { Content = new StreamContent(body) };

    private static DroppingReadStream DroppingStream(string text) => new(Encoding.UTF8.GetBytes(text));

    // Serves its bytes, then fails the next read the way a lost connection does.
    private sealed class DroppingReadStream(byte[] bytes) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position >= bytes.Length)
            {
                throw new IOException("The connection was lost.");
            }

            var count = Math.Min(buffer.Length, bytes.Length - _position);
            bytes.AsMemory(_position, count).CopyTo(buffer);
            _position += count;
            return ValueTask.FromResult(count);
        }

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed record SeenRequest(string Path, string? LastEventId);

    // Answers each request with the next scripted response (the last one repeats) and records the path and Last-Event-ID.
    private sealed class ScriptedHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] script) : HttpMessageHandler
    {
        private readonly List<SeenRequest> _requests = [];

        public IReadOnlyList<SeenRequest> Requests => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var index = _requests.Count;
            _requests.Add(new SeenRequest(request.RequestUri!.AbsolutePath, request.Headers.TryGetValues("Last-Event-ID", out var ids) ? ids.Single() : null));
            return Task.FromResult(script[Math.Min(index, script.Length - 1)](request));
        }
    }

    private sealed class HandlerClients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
