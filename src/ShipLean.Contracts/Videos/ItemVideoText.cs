using System.Text;
using ShipLean.Contracts.Errors;

namespace ShipLean.Contracts.Videos;

// YouTube's limits on a video's title and description, checked before anything is written, so a video is never refused by YouTube for its text.
public static class ItemVideoText
{
    public const int MaxTitleLength = 100;
    public const int MaxDescriptionBytes = 5000;

    public static string Title(string? title)
    {
        var clean = (title ?? string.Empty).Trim();
        if (clean.Length == 0 || clean.Length > MaxTitleLength)
        {
            throw ApiException.Validation($"The title must be 1 to {MaxTitleLength} characters.", "title");
        }

        return HasRefused(clean) ? throw ApiException.Validation("The title can't hold < or >, or a line break.", "title") : clean;
    }

    public static string Description(string? description)
    {
        var clean = (description ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (Encoding.UTF8.GetByteCount(clean) > MaxDescriptionBytes)
        {
            throw ApiException.Validation($"The description must be at most {MaxDescriptionBytes} bytes of UTF-8.", "description");
        }

        return clean.Contains('<', StringComparison.Ordinal) || clean.Contains('>', StringComparison.Ordinal)
            ? throw ApiException.Validation("The description can't hold < or >.", "description")
            : clean;
    }

    // The attachment's name: the title with the characters a file name can't carry replaced, and .mp4.
    public static string FileName(string title)
    {
        var name = new StringBuilder(title.Length + 4);
        foreach (var c in title)
        {
            name.Append(c is '/' or '\\' or ':' or '*' or '?' or '"' or '|' ? '-' : c);
        }

        return $"{name.ToString().Trim().TrimEnd('.')}.mp4";
    }

    private static bool HasRefused(string text) => text.Any(c => c is '<' or '>' || char.IsControl(c));
}
