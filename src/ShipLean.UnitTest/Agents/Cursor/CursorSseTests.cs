using System.Net;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;
using Shouldly;

namespace ShipLean.UnitTest.Agents.Cursor;

[TestFixture]
public class CursorSseTests
{
    private const string Agent = "bc-1";
    private const string Run = "run-1";
    private const string StreamPath = "/v1/agents/bc-1/runs/run-1/stream";
    private const string RunPath = "/v1/agents/bc-1/runs/run-1";

    private static readonly CursorCall Call = new("http://cursor.test", "key");

    private const string Thought = "id: 7\nevent: thought\ndata: {\"text\":\"one\"}\n\n";
    private const string Finished = "event: status\ndata: {\"status\":\"FINISHED\"}\n\n";

    private readonly ReconnectClock _time = new();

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

        events.ShouldBe([new CursorRunEvent("thought", "one", null, "7"), new CursorRunEvent("status", null, "FINISHED", "8")]);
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

    [Test]
    public async Task ReadAsync_WhenLinesEndInCarriageReturnAndLineFeed_ShouldReadThemLikeLineFeeds()
    {
        var messages = await ReadAllAsync("id: 3\r\nevent: thought\r\n: ping\r\ndata: a\r\ndata: b\r\n\r\n");

        messages.ShouldBe([new SseMessage("3", "thought", "a\nb")]);
    }

    [Test]
    public async Task ReadAsync_WhenDataHasSeveralLeadingSpaces_ShouldDropOnlyTheFirst()
    {
        var messages = await ReadAllAsync("data:   padded\n\n");

        messages.ShouldBe([new SseMessage(null, "message", "  padded")]);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheRunEndsWithATerminalStatus_ShouldNotReconnectAfterIt()
    {
        var handler = new ScriptedHandler(_ => Stream200(new DroppingReadStream(Encoding.UTF8.GetBytes(Finished))));

        var events = await CollectAsync(handler);

        events.ShouldBe([new CursorRunEvent("status", null, "FINISHED")]);
        handler.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStatusIsNotOneWeKnow_ShouldKeepReadingUntilATerminalOne()
    {
        var handler = new ScriptedHandler(_ => Stream200(Text("event: status\ndata: {\"status\":\"PAUSED\"}\n\n" + Finished)));

        var events = await CollectAsync(handler);

        events.ShouldBe([new CursorRunEvent("status", null, "PAUSED"), new CursorRunEvent("status", null, "FINISHED")]);
        handler.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStreamClosesWhileTheRunIsStillRunning_ShouldReconnectAfterTheDelay()
    {
        var handler = new ScriptedHandler(
            _ => Stream200(Text(Thought)),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"RUNNING\"}") },
            _ => Stream200(Text(Finished)));

        var events = await CollectAsync(handler);

        events.ShouldBe([new CursorRunEvent("thought", "one", null, "7"), new CursorRunEvent("status", null, "FINISHED")]);
        handler.Requests.Select(r => r.Path).ShouldBe([StreamPath, RunPath, StreamPath]);
        handler.Requests[2].LastEventId.ShouldBe("7");
    }

    [Test]
    public async Task StreamRunAsync_WhenTheStreamKeepsClosingWhileRunning_ShouldThrowAPlainRefusalAfterTheBoundedReconnects()
    {
        var handler = new ScriptedHandler(
            _ => Stream200(Text(string.Empty)),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"RUNNING\"}") });

        var refused = await Should.ThrowAsync<CursorApiException>(() => CollectAsync(handler));

        refused.Message.ShouldBe("The Cursor stream kept closing before the run ended.");
    }

    [Test]
    public async Task StreamRunAsync_WhenEachConnectionYieldsAnEventBeforeDropping_ShouldResetTheCountAndKeepGoing()
    {
        var drops = CursorAgentsHttpApi.MaxReconnects + 2;
        var script = Enumerable.Range(0, drops)
            .Select(i => (Func<HttpRequestMessage, HttpResponseMessage>)(_ => Stream200(DroppingStream($"id: {i}\nevent: thought\ndata: {{\"text\":\"t{i}\"}}\n\n"))))
            .Append(_ => Stream200(Text(Finished)))
            .ToArray();
        var handler = new ScriptedHandler(script);

        var events = await CollectAsync(handler);

        events.Count.ShouldBe(drops + 1);
        handler.Requests.Count.ShouldBe(drops + 1);
    }

    [Test]
    public async Task StreamRunAsync_WhenNoBytesArriveForTheIdleTimeout_ShouldReconnectFromTheLastEventId()
    {
        var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new ScriptedHandler(_ => Stream200(new SilentStream(Thought, blocked)), _ => Stream200(Text(Finished)));
        var task = CollectNowAsync(handler, CancellationToken.None);
        await blocked.Task;

        _time.Advance(TimeSpan.FromSeconds(90));
        await DriveAsync(task);
        var events = await task;

        events.ShouldBe([new CursorRunEvent("thought", "one", null, "7"), new CursorRunEvent("status", null, "FINISHED")]);
        handler.Requests[1].LastEventId.ShouldBe("7");
    }

    [Test]
    public async Task StreamRunAsync_WhenTheCallerCancelsWhileReading_ShouldThrowCancellationAndNotARefusal()
    {
        var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancel = new CancellationTokenSource();
        var handler = new ScriptedHandler(_ => Stream200(new SilentStream(string.Empty, blocked)));
        var task = CollectNowAsync(handler, cancel.Token);
        await blocked.Task;

        await cancel.CancelAsync();
        var caught = await CaughtAsync(task);

        caught.ShouldBeAssignableTo<OperationCanceledException>();
        handler.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task CreateRunAsync_WhenTheCallerHasCancelled_ShouldThrowCancellationAndNotARefusal()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();
        var handler = new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        var caught = await CaughtAsync(NewApi(handler).CreateRunAsync(Call, Agent, new CursorRunCreate("x", false), cancel.Token));

        caught.ShouldBeAssignableTo<OperationCanceledException>();
    }

    [Test]
    public async Task CreateRunAsync_WhenTheRefusalEchoesSecrets_ShouldScrubTheBodyAndKeepThemOutOfTheMessage()
    {
        const string Echo = "{\"error\":\"bad Bearer abcdefghijklmnop1234 and shl_as_Zz9yX8wV7uT6sR5q\"}";
        var handler = new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent(Echo) });

        var refused = await Should.ThrowAsync<CursorApiException>(() => NewApi(handler).CreateRunAsync(Call, Agent, new CursorRunCreate("x", false)));

        refused.Kind.ShouldBe(CursorRefusalKind.Auth);
        refused.Body.ShouldContain("[redacted]");
        refused.Body.ShouldNotContain("abcdefghijklmnop1234");
        refused.Body.ShouldNotContain("shl_as_Zz9yX8wV7uT6sR5q");
        refused.Message.ShouldNotContain("abcdefghijklmnop1234");
        refused.Message.ShouldNotContain("shl_as_Zz9yX8wV7uT6sR5q");
    }

    [Test]
    public async Task GetRunAsync_WhenTheAnswerIsNotWhatWasPromised_ShouldSayItCouldNotBeRead()
    {
        var handler = new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[1]") });

        var refused = await Should.ThrowAsync<CursorApiException>(() => NewApi(handler).GetRunAsync(Call, Agent, Run));

        refused.Message.ShouldBe("Cursor's answer could not be read.");
    }

    [Test]
    public async Task ListModelsAsync_WhenAModelEntryIsNull_ShouldSayTheAnswerCouldNotBeReadAndNotThrowNullReference()
    {
        var handler = new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"models\":[null]}") });

        var refused = await Should.ThrowAsync<CursorApiException>(() => NewApi(handler).ListModelsAsync(Call));

        refused.Message.ShouldBe("Cursor's answer could not be read.");
    }

    [Test]
    public async Task StreamRunAsync_WhenAnEventIsMalformed_ShouldSayItCouldNotBeRead()
    {
        var handler = new ScriptedHandler(_ => Stream200(Text("event: thought\ndata: not json\n\n")));

        var refused = await Should.ThrowAsync<CursorApiException>(() => CollectAsync(handler));

        refused.Message.ShouldBe("Cursor's answer could not be read.");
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

    private CursorAgentsHttpApi NewApi(ScriptedHandler handler) => new(new HandlerClients(handler), new CursorRefusals(), _time);

    private async Task<IReadOnlyList<CursorRunEvent>> CollectAsync(ScriptedHandler handler, CancellationToken ct = default)
    {
        var task = CollectNowAsync(handler, ct);
        await DriveAsync(task);
        return await task;
    }

    private async Task<IReadOnlyList<CursorRunEvent>> CollectNowAsync(ScriptedHandler handler, CancellationToken ct)
    {
        var events = new List<CursorRunEvent>();
        await foreach (var runEvent in NewApi(handler).StreamRunAsync(Call, Agent, Run, ct))
        {
            events.Add(runEvent);
        }

        return events;
    }

    // Moves the fake clock on once for each reconnect wait, and only after that wait has started, until the task ends.
    private async Task DriveAsync(Task task)
    {
        while (await Task.WhenAny(task, _time.Waits.WaitToReadAsync().AsTask()) != task)
        {
            _time.Waits.TryRead(out _);
            _time.Advance(CursorAgentsHttpApi.ReconnectDelay);
        }
    }

    private static async Task<Exception?> CaughtAsync(Task task)
    {
        try
        {
            await task;
            return null;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }

    private static HttpResponseMessage Stream200(Stream body)
        => new(HttpStatusCode.OK) { Content = new StreamContent(body) };

    private static MemoryStream Text(string text) => new(Encoding.UTF8.GetBytes(text));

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

    // Serves its bytes, then waits without a byte until the read is cancelled, and says so on Blocked.
    private sealed class SilentStream(string text, TaskCompletionSource blocked) : Stream
    {
        private readonly byte[] _bytes = Encoding.UTF8.GetBytes(text);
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

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position < _bytes.Length)
            {
                var count = Math.Min(buffer.Length, _bytes.Length - _position);
                _bytes.AsMemory(_position, count).CopyTo(buffer);
                _position += count;
                return ValueTask.FromResult(count);
            }

            blocked.TrySetResult();
            return new ValueTask<int>(WaitForCancelAsync(cancellationToken));
        }

        private static async Task<int> WaitForCancelAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    // A fake clock that says when a reconnect wait has started.
    private sealed class ReconnectClock : FakeTimeProvider
    {
        private readonly Channel<bool> _waits = Channel.CreateUnbounded<bool>();

        public ChannelReader<bool> Waits => _waits.Reader;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            if (dueTime == CursorAgentsHttpApi.ReconnectDelay)
            {
                _waits.Writer.TryWrite(true);
            }

            return timer;
        }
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
            cancellationToken.ThrowIfCancellationRequested();
            _requests.Add(new SeenRequest(request.RequestUri!.AbsolutePath, request.Headers.TryGetValues("Last-Event-ID", out var ids) ? ids.Single() : null));
            return Task.FromResult(script[Math.Min(index, script.Length - 1)](request));
        }
    }

    private sealed class HandlerClients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
