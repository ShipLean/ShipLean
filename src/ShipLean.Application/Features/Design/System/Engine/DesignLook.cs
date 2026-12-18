using System.Text;

namespace ShipLean.Application.Features.Design;

// The README's first paragraph after its first heading, as plain text.
internal static class DesignLook
{
    public const int MaxLength = 400;

    public static string? From(string? readme)
    {
        if (readme is null)
        {
            return null;
        }

        var lines = readme.Split('\n').Select(l => l.Trim()).ToList();
        var heading = lines.FindIndex(l => l.StartsWith('#'));
        if (heading < 0)
        {
            return null;
        }

        var paragraph = lines.Skip(heading + 1).SkipWhile(l => l.Length == 0).TakeWhile(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var text = Plain(string.Join(' ', paragraph));
        return text.Length == 0 ? null : Cut(text);
    }

    private static string Cut(string text)
    {
        if (text.Length <= MaxLength)
        {
            return text;
        }

        var room = text[..(MaxLength - 1)];
        var space = room.LastIndexOf(' ');
        return (space > 0 ? room[..space] : room).TrimEnd(',', ';', ':', '.', ' ') + "…";
    }

    // Drops emphasis marks and backticks, and keeps the text of a [link](url).
    private static string Plain(string markdown)
    {
        var text = new StringBuilder();
        var i = 0;
        while (i < markdown.Length)
        {
            var c = markdown[i];
            if (c == '[' && LinkEnd(markdown, i) is { } end)
            {
                text.Append(markdown, i + 1, markdown.IndexOf(']', i) - i - 1);
                i = end + 1;
                continue;
            }

            var insideWord = i > 0 && i + 1 < markdown.Length && char.IsLetterOrDigit(markdown[i - 1]) && char.IsLetterOrDigit(markdown[i + 1]);
            if (c is not ('*' or '`' or '_') || (c == '_' && insideWord))
            {
                text.Append(c);
            }

            i++;
        }

        return string.Join(' ', text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    // The index of the ')' that closes "[text](url)" starting at start, or null when it isn't a link.
    private static int? LinkEnd(string markdown, int start)
    {
        var close = markdown.IndexOf(']', start);
        if (close < 0 || close + 1 >= markdown.Length || markdown[close + 1] != '(')
        {
            return null;
        }

        var end = markdown.IndexOf(')', close);
        return end < 0 ? null : end;
    }
}
