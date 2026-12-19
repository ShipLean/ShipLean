using System.Text.RegularExpressions;
using ShipLean.Contracts.Inbox;

namespace ShipLean.Application.Features.Inbox;

public static partial class InboxExcerpt
{
    private const string Ellipsis = "…";

    // The comment as plain text on one line, at most InboxRules.ExcerptLength characters: a longer one is cut at the last word
    // that fits with "…".
    public static string Of(string markdown)
    {
        var plain = Whitespace().Replace(Markdig.Markdown.ToPlainText(markdown), " ").Trim();
        if (plain.Length <= InboxRules.ExcerptLength)
        {
            return plain;
        }

        var room = InboxRules.ExcerptLength - Ellipsis.Length;
        var space = plain.LastIndexOf(' ', room);
        var cut = space > 0 ? space : room;
        if (char.IsHighSurrogate(plain[cut - 1]))
        {
            cut--;
        }

        return plain[..cut].TrimEnd() + Ellipsis;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
