using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// A request with this header reads its body as Kestrel does when the sender resets the connection: the exception, while
// RequestAborted is not yet cancelled. A real socket hits that order only now and then.
internal sealed class LeavingSender : IStartupFilter
{
    public const string Header = "X-Test-Sender-Leaves";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.ContainsKey(Header))
            {
                context.Request.Body = new ResetStream();
            }

            return nextMiddleware(context);
        });
        next(app);
    };

    private sealed class ResetStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => throw new ConnectionResetException("The client has disconnected");
    }
}
