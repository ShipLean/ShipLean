using System.Runtime.CompilerServices;
using System.Text;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Reads Server-Sent Events from a stream. A block ends at a blank line; a line that starts with a colon is a comment (Cursor's keep-alive
// ping) and no event; several data lines are joined with a newline; a block with no data is no event; a block the stream ends in the
// middle of is dropped. onLine is called for every line read, comments included, so a caller can tell a quiet connection from a live one.
public static class CursorSse
{
    public static async IAsyncEnumerable<SseMessage> ReadAsync(Stream stream, Action? onLine = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? id = null;
        string? name = null;
        StringBuilder? data = null;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            onLine?.Invoke();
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
            var value = colon < 0 ? string.Empty : StripOneSpace(line[(colon + 1)..]);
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

    // The format drops one space after the colon and keeps any others.
    private static string StripOneSpace(string value) => value.StartsWith(' ') ? value[1..] : value;
}
