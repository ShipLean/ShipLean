using System.Text;

namespace ShipLean.WebApi.Features.DesignReview;

// Puts the review script into a page: just before the last real </body> (case-insensitive), or at the end when the page has none. A </body> inside an
// HTML comment, a <script> body or a <style> body is not real. Works on the page's bytes with one forward scan and never parses or re-serialises the
// page, so everything else in the page is the uploaded bytes. The tag is ASCII, so any ASCII-compatible charset is safe. A page that starts with a
// UTF-16 byte order mark is served unchanged, because an ASCII tag would decode as garbage in it (and so the review script never runs there).
public static class DesignFrameInjection
{
    private static readonly byte[] BodyEnd = Encoding.ASCII.GetBytes("</body");
    private static readonly byte[] CommentStart = Encoding.ASCII.GetBytes("<!--");
    private static readonly byte[] CommentEnd = Encoding.ASCII.GetBytes("-->");
    private static readonly (byte[] Open, byte[] Close)[] RawText =
    [
        (Encoding.ASCII.GetBytes("<script"), Encoding.ASCII.GetBytes("</script")),
        (Encoding.ASCII.GetBytes("<style"), Encoding.ASCII.GetBytes("</style")),
    ];

    public static bool IsUtf16(ReadOnlySpan<byte> html)
        => html.Length >= 2 && ((html[0] == 0xFF && html[1] == 0xFE) || (html[0] == 0xFE && html[1] == 0xFF));

    public static byte[] Inject(ReadOnlySpan<byte> html, ReadOnlySpan<byte> tag)
    {
        if (IsUtf16(html))
        {
            return html.ToArray();
        }

        var at = LastBodyEnd(html);
        var split = at < 0 ? html.Length : at;
        var result = new byte[html.Length + tag.Length];
        html[..split].CopyTo(result);
        tag.CopyTo(result.AsSpan(split));
        html[split..].CopyTo(result.AsSpan(split + tag.Length));
        return result;
    }

    private static int LastBodyEnd(ReadOnlySpan<byte> html)
    {
        var last = -1;
        var i = 0;
        while (i < html.Length)
        {
            if (html[i] != (byte)'<')
            {
                i++;
                continue;
            }

            var rest = html[i..];
            if (rest.StartsWith(CommentStart))
            {
                i += CommentStart.Length + Skip(rest[CommentStart.Length..], CommentEnd);
            }
            else if (StartsWithTag(rest, BodyEnd))
            {
                last = i;
                i += BodyEnd.Length;
            }
            else
            {
                i += SkipRawText(rest);
            }
        }

        return last;
    }

    // How far to move past a script or style element's opening tag and body, or 1 when the "<" starts something else.
    private static int SkipRawText(ReadOnlySpan<byte> rest)
    {
        foreach (var (open, close) in RawText)
        {
            if (StartsWithTag(rest, open))
            {
                return open.Length + Skip(rest[open.Length..], close, ignoreCase: true);
            }
        }

        return 1;
    }

    // The length up to the end marker's start, which the scan then reads on from (or to the end of the input when there is none, which swallows the rest of the page).
    private static int Skip(ReadOnlySpan<byte> rest, byte[] marker, bool ignoreCase = false)
    {
        for (var i = 0; i + marker.Length <= rest.Length; i++)
        {
            if (Matches(rest.Slice(i, marker.Length), marker, ignoreCase))
            {
                return i;
            }
        }

        return rest.Length;
    }

    // The name at the start of the span, followed by whitespace, '/' or '>' (so <body-card> and <scripts> are other tags).
    private static bool StartsWithTag(ReadOnlySpan<byte> rest, byte[] name)
    {
        if (rest.Length <= name.Length || !Matches(rest[..name.Length], name, ignoreCase: true))
        {
            return false;
        }

        return rest[name.Length] is (byte)'>' or (byte)'/' or (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\r' or (byte)'\f';
    }

    private static bool Matches(ReadOnlySpan<byte> candidate, byte[] expected, bool ignoreCase)
    {
        for (var i = 0; i < expected.Length; i++)
        {
            var b = ignoreCase && candidate[i] is >= (byte)'A' and <= (byte)'Z' ? candidate[i] + 32 : candidate[i];
            if (b != expected[i])
            {
                return false;
            }
        }

        return true;
    }
}
