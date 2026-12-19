using System.Text;

namespace ShipLean.WebApi.Features.DesignReview;

// Puts the review script into a page: just before the last </body> (case-insensitive), or at the end when the page has none. Works on the page's bytes
// and never parses or re-serialises it, so everything else in the page is the uploaded bytes. The tag is ASCII, so any ASCII-compatible charset is safe.
public static class DesignFrameInjection
{
    private static readonly byte[] BodyEnd = Encoding.ASCII.GetBytes("</body");

    public static byte[] Inject(ReadOnlySpan<byte> html, ReadOnlySpan<byte> tag)
    {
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
        for (var i = html.Length - BodyEnd.Length; i >= 0; i--)
        {
            if (Matches(html.Slice(i, BodyEnd.Length)))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool Matches(ReadOnlySpan<byte> candidate)
    {
        for (var i = 0; i < BodyEnd.Length; i++)
        {
            var b = candidate[i];
            if ((b is >= (byte)'A' and <= (byte)'Z' ? b + 32 : b) != BodyEnd[i])
            {
                return false;
            }
        }

        return true;
    }
}
