using System.Buffers;
using System.Text;

namespace ShipLean.Application.Features.Findings.Intake;

// Text from a sender that PostgreSQL can store: no U+0000 and no surrogate without its other half.
internal static class FindingsText
{
    public static bool IsStorable(string text)
    {
        var rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(rest, out var rune, out var read) != OperationStatus.Done || rune.Value == 0)
            {
                return false;
            }

            rest = rest[read..];
        }

        return true;
    }
}
