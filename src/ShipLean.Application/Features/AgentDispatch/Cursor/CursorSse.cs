using System.Runtime.CompilerServices;
using System.Text;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// One Server-Sent Event: the id field (the resume point), the event name ("message" when the block has none) and the data lines joined by "\n".
public sealed record SseMessage(string? Id, string Event, string Data);

// Reads Server-Sent Events from a stream. A block ends at a blank line; a line that starts with a colon is a comment (Cursor's keep-alive
// ping) and no event; several data lines are joined with a newline; a block with no data is no event; a block the stream ends in the
// middle of is dropped.
public static class CursorSse
{
    public static async IAsyncEnumerable<SseMessage> ReadAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? id = null;
        string? name = null;
        StringBuilder? data = null;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line.Length == 0)
            {
                if (data is not null)
                {
                    yield return new SseMessage(id, name ?? "message", data.ToString());
                }

                name = null;
                data = null;
                continue;
            }

            if (line[0] == ':')
            {
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            var field = colon < 0 ? line : line[..colon];
            var value = colon < 0 ? string.Empty : line[(colon + 1)..].TrimStart(' ');
            switch (field)
            {
                case "id":
                    id = value;
                    break;
                case "event":
                    name = value;
                    break;
                case "data":
                    data = data is null ? new StringBuilder(value) : data.Append('\n').Append(value);
                    break;
            }
        }
    }
}
